//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Dao.Tests.Database;
using NosCore.Dao.Tests.Database.Entities.SimpleEntities;
using NosCore.Dao.Tests.TestsModels.SimpleModels;
using Microsoft.Extensions.Logging;

namespace NosCore.Dao.Tests
{
    [TestClass]
    public class SimpleEntityDaoTests
    {
        private Dao<SimpleEntity, SimpleDto, int> _dao = null!;
        private DbContextBuilder _dbContextBuilder = null!;

        [TestInitialize]
        public void Setup()
        {
            _dbContextBuilder = new DbContextBuilder();
            _dao =
                new Dao<SimpleEntity, SimpleDto, int>(new Mock<ILogger<Dao<SimpleEntity, SimpleDto, int>>>().Object, TestLogLanguage.Instance, _dbContextBuilder.CreateContext, TestMapper.Instance);
        }

        [TestMethod]
        public async Task CanInsertDto()
        {
            var simpleDto = new SimpleDto { Key = 8, Value = "test" };
            await _dao.TryInsertOrUpdateAsync(simpleDto).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList();
            Assert.HasCount(1, loadAll);
            Assert.AreEqual(8, loadAll.First().Key);
            Assert.AreEqual("test", loadAll.First().Value);
        }

        [TestMethod]
        public async Task CanReplaceDto()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            otherContext.Set<SimpleEntity>().Add(new SimpleEntity { Key = 8, Value = "test" });
            await otherContext.SaveChangesAsync().ConfigureAwait(false);
            var simpleDto = new SimpleDto { Key = 8, Value = "blabla" };
            await _dao.TryInsertOrUpdateAsync(simpleDto).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList();
            Assert.HasCount(1, loadAll);
            Assert.AreEqual(8, loadAll.First().Key);
            Assert.AreEqual("blabla", loadAll.First().Value);
        }

        [TestMethod]
        public async Task CanInsertMultipleDtos()
        {
            var simpleDtos = new List<SimpleDto>
            {
                new SimpleDto {Key = 8, Value = "blabla"},
                new SimpleDto {Key = 9, Value = "test"}
            };

            await _dao.TryInsertOrUpdateAsync(simpleDtos).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().OrderBy(s => s.Key).ToList();
            Assert.HasCount(2, loadAll);
            Assert.AreEqual(8, loadAll.First().Key);
            Assert.AreEqual("blabla", loadAll.First().Value);
            Assert.AreEqual(9, loadAll.Skip(1).First().Key);
            Assert.AreEqual("test", loadAll.Skip(1).First().Value);
        }

        [TestMethod]
        public async Task CanInsertAndReplaceMultipleDtos()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>().AddAsync(new SimpleEntity { Key = 8, Value = "thisisatest" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            var simpleDtos = new List<SimpleDto>
            {
                new SimpleDto {Key = 8, Value = "blabla"},
                new SimpleDto {Key = 9, Value = "test"}
            };

            await _dao.TryInsertOrUpdateAsync(simpleDtos).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().OrderBy(s => s.Key).ToList();
            Assert.HasCount(2, loadAll);
            Assert.AreEqual(8, loadAll.First().Key);
            Assert.AreEqual("blabla", loadAll.First().Value);
            Assert.AreEqual(9, loadAll.Skip(1).First().Key);
            Assert.AreEqual("test", loadAll.Skip(1).First().Value);
        }

        [TestMethod]
        public async Task CanLoadAllAsync()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>()
                .AddRangeAsync(new SimpleEntity { Key = 8, Value = "thisisatest" }, new SimpleEntity { Key = 9, Value = "test" });
            await otherContext.SaveChangesAsync();

            var loadAll = await _dao.LoadAllAsync();

            CollectionAssert.AreEquivalent(new[] { 8, 9 }, loadAll.Select(dto => dto.Key).ToArray());
            Assert.AreEqual("test", loadAll.Single(dto => dto.Key == 9).Value);
        }

        [TestMethod]
        public async Task CanLoadAll()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>()
                .AddRangeAsync(new SimpleEntity { Key = 8, Value = "thisisatest" }, new SimpleEntity { Key = 9, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            var loadAll = _dao.LoadAll().ToList();
            Assert.HasCount(2, loadAll);
            Assert.AreEqual(8, loadAll.First().Key);
            Assert.AreEqual("thisisatest", loadAll.First().Value);
            Assert.AreEqual(9, loadAll.Skip(1).First().Key);
            Assert.AreEqual("test", loadAll.Skip(1).First().Value);
        }

        [TestMethod]
        public async Task AutoIncrementIsWorking()
        {
            var simpleDto = new SimpleDto { Key = 0, Value = "test" };
            var result = await _dao.TryInsertOrUpdateAsync(simpleDto).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList();
            Assert.HasCount(1, loadAll);
            Assert.AreEqual(1, loadAll.First().Key);
            Assert.AreEqual("test", loadAll.First().Value);

            Assert.IsNotNull(result);
            Assert.AreEqual(1, result.Key);
            Assert.AreEqual("test", result.Value);
        }

        [TestMethod]
        public async Task AnInsertGivesTheDtoItsGeneratedKey()
        {
            var simpleDto = new SimpleDto { Key = 0, Value = "test" };
            await _dao.TryInsertOrUpdateAsync(simpleDto).ConfigureAwait(false);

            Assert.AreEqual(_dbContextBuilder.CreateContext().Set<SimpleEntity>().Single().Key, simpleDto.Key);
        }

        [TestMethod]
        public async Task ABatchInsertGivesEachDtoItsGeneratedKey()
        {
            var simpleDtos = new List<SimpleDto>
            {
                new SimpleDto { Key = 0, Value = "first" },
                new SimpleDto { Key = 0, Value = "second" }
            };

            Assert.IsTrue(await _dao.TryInsertOrUpdateAsync(simpleDtos).ConfigureAwait(false));

            var stored = _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToDictionary(s => s.Value!, s => s.Key);
            Assert.AreEqual(stored["first"], simpleDtos[0].Key);
            Assert.AreEqual(stored["second"], simpleDtos[1].Key);
        }

        [TestMethod]
        public async Task ABatchUpsertedAgainUpdatesTheRowsItInserted()
        {
            var simpleDtos = new List<SimpleDto> { new SimpleDto { Key = 0, Value = "first" } };
            Assert.IsTrue(await _dao.TryInsertOrUpdateAsync(simpleDtos).ConfigureAwait(false));
            var key = simpleDtos[0].Key;

            simpleDtos[0].Value = "changed";
            Assert.IsTrue(await _dao.TryInsertOrUpdateAsync(simpleDtos).ConfigureAwait(false));

            var stored = _dbContextBuilder.CreateContext().Set<SimpleEntity>().Single();
            Assert.AreEqual(key, stored.Key);
            Assert.AreEqual("changed", stored.Value);
        }

        [TestMethod]
        public async Task CanDelete()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>().AddAsync(new SimpleEntity { Key = 8, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            var deleted = await _dao.TryDeleteAsync(8).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList();
            Assert.HasCount(0, loadAll);
            Assert.IsNotNull(deleted);
            Assert.AreEqual(8, deleted.Key);
            Assert.AreEqual("test", deleted.Value);
        }

        [TestMethod]
        public async Task DeleteOnNotFoundReturnNull()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>().AddAsync(new SimpleEntity { Key = 8, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            var deleted = await _dao.TryDeleteAsync(9).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList();
            Assert.HasCount(1, loadAll);
            Assert.IsNull(deleted);
        }

        [TestMethod]
        public async Task DeleteWorksWithListOfKeys()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>().AddRangeAsync(new SimpleEntity { Key = 8, Value = "test" }, new SimpleEntity { Key = 9, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            var deleted = await _dao.TryDeleteAsync(new[] { 9, 8 }).ConfigureAwait(false);
            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList();
            Assert.HasCount(0, loadAll);
            Assert.AreEqual(2, deleted!.Count());
        }

        [TestMethod]
        public async Task DeleteWorksWithListOfKeysButSomeMissingObjects()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>().AddAsync(new SimpleEntity { Key = 8, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            var deleted = (await _dao.TryDeleteAsync(new[] { 9, 8 }).ConfigureAwait(false))!.ToList();
            var loadAll = _dbContextBuilder.CreateContext().Set<SimpleEntity>().ToList();
            Assert.HasCount(0, loadAll);
            Assert.IsNotNull(deleted);
            Assert.AreEqual(1, deleted.Count());
            Assert.AreEqual(8, deleted.First().Key);
            Assert.AreEqual("test", deleted.First().Value);
        }

        [TestMethod]
        public async Task CanUseWhereClause()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>()
                .AddRangeAsync(new SimpleEntity { Key = 8, Value = "thisisatest" }, new SimpleEntity { Key = 9, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            var loadAll = await _dao.Where(s => s.Key == 9).ToListAsync();
            Assert.HasCount(1, loadAll);
            Assert.AreEqual(9, loadAll.First().Key);
            Assert.AreEqual("test", loadAll.First().Value);
        }

        [TestMethod]
        public async Task AQueryComposesOrderingPagingAndProjectionInTheDatabase()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>().AddRangeAsync(
                new SimpleEntity { Key = 7, Value = "b" }, new SimpleEntity { Key = 8, Value = "c" },
                new SimpleEntity { Key = 9, Value = "a" });
            await otherContext.SaveChangesAsync();

            var topTwo = await _dao.Where(s => s.Key > 6).OrderByDescending(s => s.Value).Take(2).ToListAsync();
            var keys = await _dao.Where(s => s.Key > 6).OrderBy(s => s.Key).Select(s => s.Key).ToListAsync();

            CollectionAssert.AreEqual(new[] { "c", "b" }, topTwo.Select(s => s.Value).ToArray());
            CollectionAssert.AreEqual(new[] { 7, 8, 9 }, keys);
        }

        [TestMethod]
        public async Task AQueryRunsScalarAndSingleRowOperators()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>().AddRangeAsync(
                new SimpleEntity { Key = 8, Value = "thisisatest" }, new SimpleEntity { Key = 9, Value = "test" });
            await otherContext.SaveChangesAsync();

            Assert.AreEqual(2, await _dao.Where(s => s.Key > 7).CountAsync());
            Assert.IsTrue(await _dao.Where(s => s.Value == "test").AnyAsync());
            Assert.AreEqual(9, (await _dao.Where(s => s.Key > 7).OrderBy(s => s.Value).FirstOrDefaultAsync())?.Key);
            Assert.IsNull(await _dao.Where(s => s.Key > 100).FirstOrDefaultAsync());
            Assert.AreEqual(17, await _dao.Where(s => s.Key > 7).SumAsync(s => s.Key));
        }

        [TestMethod]
        public async Task AProjectionKeepsTheTypeItBuildsAndAnUpcastRowIsStillADto()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>().AddRangeAsync(
                new SimpleEntity { Key = 8, Value = "a" }, new SimpleEntity { Key = 9, Value = "b" });
            await otherContext.SaveChangesAsync();

            var built = await _dao.Where(s => s.Key > 7).OrderBy(s => s.Key)
                .Select(s => new SimpleDto { Key = s.Key, Value = s.Value + "!" }).ToListAsync();
            var upcast = await _dao.Where(s => s.Key > 7).Cast<object>().ToListAsync();
            var first = await _dao.Where(s => s.Key > 7).OrderBy(s => s.Key).Cast<object>().FirstOrDefaultAsync();

            CollectionAssert.AreEqual(new[] { "a!", "b!" }, built.Select(s => s.Value).ToArray());
            Assert.IsTrue(upcast.All(row => row is SimpleDto));
            Assert.AreEqual(8, (first as SimpleDto)?.Key);
        }

        [TestMethod]
        public void AQueryIsNeverReadSynchronously()
        {
            Assert.ThrowsExactly<NotSupportedException>(() => _dao.Where(s => s.Key > 7).ToList());
            Assert.ThrowsExactly<NotSupportedException>(() => _dao.Where(s => s.Key > 7).Count());
        }

        [TestMethod]
        public async Task ASingleRowCanBeFoundWithAConditionInsideTheCondition()
        {
            await _dao.TryInsertOrUpdateAsync(new[] { new SimpleDto { Key = 8, Value = "a" }, new SimpleDto { Key = 9, Value = "b" } }).OrThrowAsync();
            var wanted = new[] { 9, 10 };

            var found = await _dao.FirstOrDefaultAsync(s => wanted.Any(key => key == s.Key));

            Assert.AreEqual("b", found?.Value);
        }

        [TestMethod]
        public async Task AWhereClauseCanUseCapturedValues()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>()
                .AddRangeAsync(new SimpleEntity { Key = 8, Value = "thisisatest" }, new SimpleEntity { Key = 9, Value = "test" });
            await otherContext.SaveChangesAsync();
            var key = 9;
            var wanted = new SimpleDto { Key = 8, Value = "thisisatest" };

            var byLocal = await _dao.Where(s => s.Key == key).ToListAsync();
            var byMember = await _dao.FirstOrDefaultAsync(s => s.Value == wanted.Value);

            Assert.AreEqual(9, byLocal.Single().Key);
            Assert.AreEqual(8, byMember?.Key);
        }

        [TestMethod]
        public async Task FirstOrDefaultReturnObject()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>()
                .AddRangeAsync(new SimpleEntity { Key = 8, Value = "thisisatest" }, new SimpleEntity { Key = 9, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            var dto = await _dao.FirstOrDefaultAsync(s => s.Key == 9).ConfigureAwait(false);
            Assert.IsNotNull(dto);
            Assert.AreEqual(9, dto.Key);
            Assert.AreEqual("test", dto.Value);
        }

        [TestMethod]

        public async Task FirstOrDefaultReturnNullWhenNotFoundObject()
        {
            var otherContext = _dbContextBuilder.CreateContext();
            await otherContext.Set<SimpleEntity>()
                .AddRangeAsync(new SimpleEntity { Key = 8, Value = "thisisatest" }, new SimpleEntity { Key = 9, Value = "test" }).ConfigureAwait(false);
            await otherContext.SaveChangesAsync().ConfigureAwait(false);

            var dto = await _dao.FirstOrDefaultAsync(s => s.Key == 10).ConfigureAwait(false);
            Assert.IsNull(dto);
        }
    

        public sealed class LongKeyDto
        {
            public long Key { get; set; }
        }

        public sealed class NullableKeyDto
        {
            public int? Key { get; set; }
        }

        [TestMethod]
        public void ADtoKeyedWithAnotherTypeThanItsEntityIsRefused()
        {
            var exception = Assert.ThrowsExactly<System.InvalidOperationException>(() =>
                new Dao<SimpleEntity, LongKeyDto, long>(new Mock<ILogger<Dao<SimpleEntity, LongKeyDto, long>>>().Object, TestLogLanguage.Instance,
                    _dbContextBuilder.CreateContext, new Mock<IDaoMapper<SimpleEntity, LongKeyDto>>().Object));
            Assert.Contains(nameof(LongKeyDto.Key), exception.Message);
        }

        [TestMethod]
        public void ANullableDtoKeyOfTheEntitysKeyTypeIsAccepted()
        {
            _ = new Dao<SimpleEntity, NullableKeyDto, int>(new Mock<ILogger<Dao<SimpleEntity, NullableKeyDto, int>>>().Object, TestLogLanguage.Instance,
                _dbContextBuilder.CreateContext, new Mock<IDaoMapper<SimpleEntity, NullableKeyDto>>().Object);
        }
    }
}
