//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using System;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Tests.Database;
using NosCore.Dao.Tests.Database.Entities.SimpleEntities;
using NosCore.Dao.Tests.TestsModels.SimpleModels;
using Microsoft.Extensions.Logging;

namespace NosCore.Dao.Tests
{
    [TestClass]
    public class DaoTransactionScopeTests
    {
        private Dao<SimpleEntity, SimpleDto, int> _dao = null!;
        private DbContextBuilder _dbContextBuilder = null!;
        private DaoTransactionScope _scope = null!;

        [TestInitialize]
        public void Setup()
        {
            _dbContextBuilder = new DbContextBuilder();
            _dao = new Dao<SimpleEntity, SimpleDto, int>(
                new Mock<ILogger<Dao<SimpleEntity, SimpleDto, int>>>().Object, TestLogLanguage.Instance, _dbContextBuilder.CreateContext, TestMapper.Instance);
            _scope = new DaoTransactionScope(_dbContextBuilder.CreateContext);
        }

        [TestMethod]
        public async Task CommittedScopePersistsEveryOperation()
        {
            await using (var transaction = _scope.Begin())
            {
                await _dao.TryInsertOrUpdateAsync(new SimpleDto { Key = 1, Value = "first" }).ConfigureAwait(false);
                await _dao.TryInsertOrUpdateAsync(new SimpleDto { Key = 2, Value = "second" }).ConfigureAwait(false);
                await transaction.CommitAsync().ConfigureAwait(false);
            }

            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList();
            Assert.HasCount(2, loadAll);
        }

        [TestMethod]
        public async Task UncommittedScopeRollsEveryOperationBack()
        {
            await using (_scope.Begin())
            {
                await _dao.TryInsertOrUpdateAsync(new SimpleDto { Key = 1, Value = "first" }).ConfigureAwait(false);
                await _dao.TryInsertOrUpdateAsync(new SimpleDto { Key = 2, Value = "second" }).ConfigureAwait(false);
            }

            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList();
            Assert.IsEmpty(loadAll);
        }

        [TestMethod]
        public async Task OperationsInsideTheScopeSeeEachOther()
        {
            await using (var transaction = _scope.Begin())
            {
                await _dao.TryInsertOrUpdateAsync(new SimpleDto { Key = 1, Value = "first" }).ConfigureAwait(false);
                var found = await _dao.FirstOrDefaultAsync(s => s.Key == 1).ConfigureAwait(false);
                Assert.IsNotNull(found);
                Assert.AreEqual("first", found.Value);
                await transaction.CommitAsync().ConfigureAwait(false);
            }
        }

        [TestMethod]
        public async Task OperationsAfterTheScopeUseFreshContexts()
        {
            await using (_scope.Begin())
            {
                await _dao.TryInsertOrUpdateAsync(new SimpleDto { Key = 1, Value = "rolled back" }).ConfigureAwait(false);
            }

            await _dao.TryInsertOrUpdateAsync(new SimpleDto { Key = 2, Value = "kept" }).ConfigureAwait(false);

            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList();
            Assert.HasCount(1, loadAll);
            Assert.AreEqual(2, loadAll.First().Key);
        }

        [TestMethod]
        public async Task ParallelChildTasksInsideOneScopeAreSerialized()
        {
            await using (var transaction = _scope.Begin())
            {
                await Task.WhenAll(
                    Task.Run(() => _dao.TryInsertOrUpdateAsync(new SimpleDto { Key = 1, Value = "first" })),
                    Task.Run(() => _dao.TryInsertOrUpdateAsync(new SimpleDto { Key = 2, Value = "second" }))).ConfigureAwait(false);
                await transaction.CommitAsync().ConfigureAwait(false);
            }

            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList();
            Assert.HasCount(2, loadAll);
        }

        [TestMethod]
        public async Task NestedScopesAreRejectedButSequentialScopesWork()
        {
            await using (_scope.Begin())
            {
                Assert.Throws<System.InvalidOperationException>(() => _scope.Begin());
            }

            await using (var transaction = _scope.Begin())
            {
                await _dao.TryInsertOrUpdateAsync(new SimpleDto { Key = 5, Value = "second scope" }).ConfigureAwait(false);
                await transaction.CommitAsync().ConfigureAwait(false);
            }

            Assert.HasCount(1, _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList());
        }

        [TestMethod]
        public async Task ConcurrentFlowsDoNotShareAScope()
        {
            var second = new DbContextBuilder();
            var secondDao = new Dao<SimpleEntity, SimpleDto, int>(
                new Mock<ILogger<Dao<SimpleEntity, SimpleDto, int>>>().Object, TestLogLanguage.Instance, second.CreateContext, TestMapper.Instance);

            async Task RolledBackFlow()
            {
                await Task.Yield();
                await using (_scope.Begin())
                {
                    await _dao.TryInsertOrUpdateAsync(new SimpleDto { Key = 1, Value = "rolled back" }).ConfigureAwait(false);
                }
            }

            async Task PlainFlow()
            {
                await Task.Yield();
                await secondDao.TryInsertOrUpdateAsync(new SimpleDto { Key = 3, Value = "kept" }).ConfigureAwait(false);
            }

            await Task.WhenAll(RolledBackFlow(), PlainFlow()).ConfigureAwait(false);

            Assert.IsEmpty(_dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList());
            Assert.HasCount(1, second.CreateContext().Set<SimpleEntity>().ToList());
        }

        [TestMethod]
        public async Task ReadingEverythingInsideAScopeTracksNothing()
        {
            await _dao.TryInsertOrUpdateAsync(new[] { new SimpleDto { Key = 1, Value = "first" }, new SimpleDto { Key = 2, Value = "second" } });

            await using (_scope.Begin())
            {
                Assert.HasCount(2, _dao.LoadAll().ToList());
                Assert.HasCount(2, await _dao.LoadAllAsync());
                Assert.IsEmpty(_dbContextBuilder.CreatedContexts.Last().ChangeTracker.Entries());
            }
        }

        [TestMethod]
        public void AContextWhoseTransactionFailsToStartIsDisposed()
        {
            var failing = new FailingTransactionInterceptor();
            var builder = new DbContextBuilder(failing);
            var scope = new DaoTransactionScope(() =>
            {
                var context = builder.CreateContext();
                failing.Fails = true;
                return context;
            });

            Assert.ThrowsExactly<InvalidOperationException>(() => scope.Begin());

            Assert.ThrowsExactly<ObjectDisposedException>(() => _ = builder.CreatedContexts.Single().Model);
        }

        // Creating the test database runs in a transaction of its own, so the failure starts after it.
        private sealed class FailingTransactionInterceptor : DbTransactionInterceptor
        {
            public bool Fails { get; set; }

            public override InterceptionResult<DbTransaction> TransactionStarting(DbConnection connection,
                TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result) =>
                Fails ? throw new InvalidOperationException("The transaction cannot start.") : result;
        }
    }
}
