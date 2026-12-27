//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Tests.Database;
using NosCore.Dao.Tests.Database.Entities.CompositeTphEntities;
using NosCore.Dao.Tests.TestsModels.CompositeModels;
using Microsoft.Extensions.Logging;

namespace NosCore.Dao.Tests
{
    [TestClass]
    public class CompositeEntityDaoTests
    {
        private Dao<CompositeEntity, CompositeDto, (int, int)> _dao = null!;
        private DbContextBuilder _dbContextBuilder = null!;

        [TestInitialize]
        public void Setup()
        {
            _dbContextBuilder = new DbContextBuilder();
            _dao =
                new Dao<CompositeEntity, CompositeDto, (int, int)>(new Mock<ILogger<Dao<CompositeEntity, CompositeDto, (int, int)>>>().Object, TestLogLanguage.Instance, _dbContextBuilder.CreateContext, TestMapper.Instance);
        }

        [TestMethod]
        public async Task CanInsertDto()
        {
            var compositeDto = new CompositeDto { Key1 = 8, Key2 = 8, Value = "test" };
            await _dao.TryInsertOrUpdateAsync(compositeDto).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<CompositeEntity>().ToList();
            Assert.HasCount(1, loadAll);
            Assert.AreEqual(8, loadAll.First().Key1);
            Assert.AreEqual(8, loadAll.First().Key2);
            Assert.AreEqual("test", loadAll.First().Value);
        }

        [TestMethod]
        public async Task CanReplaceDto()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            otherContext.Set<CompositeEntity>().Add(new CompositeEntity { Key1 = 8, Key2 = 8, Value = "test" });
            var compositeDto = new CompositeDto { Key1 = 8, Key2 = 8, Value = "blabla" };
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            await _dao.TryInsertOrUpdateAsync(compositeDto).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<CompositeEntity>().ToList();
            Assert.HasCount(1, loadAll);
            Assert.AreEqual(8, loadAll.First().Key1);
            Assert.AreEqual(8, loadAll.First().Key2);
            Assert.AreEqual("blabla", loadAll.First().Value);
        }

        [TestMethod]
        public async Task CanUpsertAndDeleteALargeBatch()
        {
            var keys = Enumerable.Range(1, 5000).Select(i => (i, i + 1)).ToList();

            Assert.IsTrue(await _dao.TryInsertOrUpdateAsync(keys.Select(key => new CompositeDto { Key1 = key.Item1, Key2 = key.Item2 })));
            Assert.HasCount(keys.Count, await _dao.TryDeleteAsync(keys) ?? []);
        }

        [TestMethod]
        public async Task ARepeatedKeyIsDeletedOnceWithoutTracking()
        {
            var dao = new Dao<CompositeEntity, CompositeDto, (int, int)>(new Mock<ILogger<Dao<CompositeEntity, CompositeDto, (int, int)>>>().Object, TestLogLanguage.Instance, () =>
            {
                var context = _dbContextBuilder.CreateContext();
                context.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
                return context;
            }, TestMapper.Instance);
            await _dao.TryInsertOrUpdateAsync(new CompositeDto { Key1 = 8, Key2 = 8, Value = "test" });

            Assert.HasCount(1, await dao.TryDeleteAsync(Enumerable.Repeat((8, 8), 300)) ?? []);
        }

        [TestMethod]
        public async Task CanInsertMultipleDtos()
        {
            var compositeDtos = new List<CompositeDto>
            {
                new CompositeDto {Key1 = 8, Key2 = 8, Value = "blabla"},
                new CompositeDto {Key1 = 9, Key2 = 9, Value = "test"}
            };

            await _dao.TryInsertOrUpdateAsync(compositeDtos).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<CompositeEntity>().OrderBy(s => s.Key1).ToList();
            Assert.HasCount(2, loadAll);
            Assert.AreEqual(8, loadAll.First().Key1);
            Assert.AreEqual(8, loadAll.First().Key2);
            Assert.AreEqual("blabla", loadAll.First().Value);
            Assert.AreEqual(9, loadAll.Skip(1).First().Key1);
            Assert.AreEqual(9, loadAll.Skip(1).First().Key2);
            Assert.AreEqual("test", loadAll.Skip(1).First().Value);
        }

        [TestMethod]
        public async Task CanInsertAndReplaceMultipleDtos()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<CompositeEntity>().AddAsync(new CompositeEntity { Key1 = 8, Key2 = 8, Value = "thisisatest" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            var compositeDtos = new List<CompositeDto>
            {
                new CompositeDto {Key1 = 8,Key2 = 8, Value = "blabla"},
                new CompositeDto {Key1 = 9,Key2 = 9, Value = "test"}
            };

            await _dao.TryInsertOrUpdateAsync(compositeDtos).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<CompositeEntity>().OrderBy(s => s.Key1).ToList();
            Assert.HasCount(2, loadAll);
            Assert.AreEqual(8, loadAll.First().Key1);
            Assert.AreEqual(8, loadAll.First().Key2);
            Assert.AreEqual("blabla", loadAll.First().Value);
            Assert.AreEqual(9, loadAll.Skip(1).First().Key1);
            Assert.AreEqual(9, loadAll.Skip(1).First().Key2);
            Assert.AreEqual("test", loadAll.Skip(1).First().Value);
        }

        [TestMethod]
        public async Task CanLoadAll()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<CompositeEntity>()
                .AddRangeAsync(new CompositeEntity { Key1 = 8, Key2 = 8, Value = "thisisatest" }, new CompositeEntity { Key2 = 9, Key1 = 9, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            var loadAll = _dao.LoadAll().ToList();
            Assert.HasCount(2, loadAll);
            Assert.AreEqual(8, loadAll.First().Key1);
            Assert.AreEqual(8, loadAll.First().Key2);
            Assert.AreEqual("thisisatest", loadAll.First().Value);
            Assert.AreEqual(9, loadAll.Skip(1).First().Key1);
            Assert.AreEqual(9, loadAll.Skip(1).First().Key2);
            Assert.AreEqual("test", loadAll.Skip(1).First().Value);
        }

        [TestMethod]
        public async Task CanDelete()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<CompositeEntity>().AddAsync(new CompositeEntity { Key1 = 8, Key2 = 9, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            var id = (8, 9);
            var deleted = await _dao.TryDeleteAsync(id).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<CompositeEntity>().ToList();
            Assert.HasCount(0, loadAll);
            Assert.IsNotNull(deleted);
            Assert.AreEqual(8, deleted.Key1);
            Assert.AreEqual(9, deleted.Key2);
            Assert.AreEqual("test", deleted.Value);
        }

        [TestMethod]
        public async Task DeleteOnNotFoundReturnNull()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<CompositeEntity>().AddAsync(new CompositeEntity { Key1 = 8, Key2 = 8, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);
            var id = (9, 9);
            var deleted = await _dao.TryDeleteAsync(id).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<CompositeEntity>().ToList();
            Assert.HasCount(1, loadAll);
            Assert.IsNull(deleted);
        }

        [TestMethod]
        public async Task DeleteWorksWithListOfKeys()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<CompositeEntity>().AddRangeAsync(new CompositeEntity { Key1 = 8, Key2 = 8, Value = "test" }, new CompositeEntity { Key1 = 9, Key2 = 9, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);
            var ids = new List<(int, int)> { (9, 9), (8, 8) };
            var deleted = await _dao.TryDeleteAsync(ids).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<CompositeEntity>()!.ToList();
            Assert.HasCount(0, loadAll);
            Assert.AreEqual(2, deleted!.Count());
        }

        [TestMethod]
        public async Task DeleteWorksWithListOfKeysButSomeMissingObjects()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<CompositeEntity>().AddAsync(new CompositeEntity { Key1 = 8, Key2 = 8, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);
            var ids = new List<(int, int)> { (9, 9), (8, 8) };
            var deleted = (await _dao.TryDeleteAsync(ids).ConfigureAwait(false))!.ToList();
            var loadAll = _dbContextBuilder.CreateContext().Set<CompositeEntity>().ToList();
            Assert.HasCount(0, loadAll);
            Assert.IsNotNull(deleted);
            Assert.AreEqual(1, deleted.Count());
            Assert.AreEqual(8, deleted.First().Key1);
            Assert.AreEqual(8, deleted.First().Key2);
            Assert.AreEqual("test", deleted.First().Value);
        }
    }
}
