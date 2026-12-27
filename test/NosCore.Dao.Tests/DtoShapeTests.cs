//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NosCore.Dao.Interfaces;
using NosCore.Dao.Tests.Database;
using NosCore.Dao.Tests.Database.Entities.CompositeTphEntities;
using NosCore.Dao.Tests.Database.Entities.SimpleEntities;

namespace NosCore.Dao.Tests
{
    /// <summary>DTOs that do not declare their members the way their entity does.</summary>
    [TestClass]
    public class DtoShapeTests
    {
        private readonly DbContextBuilder _contexts = new();

        private Dao<SimpleEntity, DerivedDto, int> Derived => new(
            NullLogger<Dao<SimpleEntity, DerivedDto, int>>.Instance, TestLogLanguage.Instance, _contexts.CreateContext, new Mapper());

        private Dao<CompositeEntity, ReversedKeyDto, (int, int)> Reversed => new(
            NullLogger<Dao<CompositeEntity, ReversedKeyDto, (int, int)>>.Instance, TestLogLanguage.Instance, _contexts.CreateContext, new Mapper());

        [TestMethod]
        public async Task FirstOrDefaultMatchesAMemberTheDtoInherits()
        {
            await Derived.TryInsertOrUpdateAsync(new DerivedDto { Key = 8, Value = "test" });

            var found = await Derived.FirstOrDefaultAsync(dto => dto.Key == 8);

            Assert.AreEqual("test", found?.Value);
        }

        [TestMethod]
        public async Task FirstOrDefaultWithoutAMatchGivesAStructDtoAtItsDefault()
        {
            var dao = new Dao<SimpleEntity, StructDto, int>(
                NullLogger<Dao<SimpleEntity, StructDto, int>>.Instance, TestLogLanguage.Instance, _contexts.CreateContext, new Mapper());

            Assert.AreEqual(default, await dao.FirstOrDefaultAsync(dto => dto.Key == 9));
        }

        [TestMethod]
        public async Task AKeyDeclaredInAnotherOrderThanTheEntitysUpdatesItsOwnRow()
        {
            await Reversed.TryInsertOrUpdateAsync(new ReversedKeyDto { Key1 = 1, Key2 = 2, Value = "old" });

            var updated = await Reversed.TryInsertOrUpdateAsync(new ReversedKeyDto { Key1 = 1, Key2 = 2, Value = "new" });

            Assert.IsNotNull(updated);
            Assert.AreEqual("new", _contexts.CreateContext().Set<CompositeEntity>().Single().Value);
        }

        [TestMethod]
        public async Task SingleAndBatchDeletesReadAKeyInTheEntitysOrder()
        {
            await Reversed.TryInsertOrUpdateAsync(new List<ReversedKeyDto>
            {
                new() { Key1 = 1, Key2 = 2 }, new() { Key1 = 3, Key2 = 4 },
            });

            await Reversed.TryDeleteAsync((1, 2));
            await Reversed.TryDeleteAsync(new[] { (3, 4) });

            Assert.IsFalse(await _contexts.CreateContext().Set<CompositeEntity>().AnyAsync());
        }

        private class KeyedDto
        {
            public int Key { get; set; }
        }

        private sealed class DerivedDto : KeyedDto
        {
            public string? Value { get; set; }
        }

        private record struct StructDto(int Key);

        private sealed class ReversedKeyDto
        {
            public string? Value { get; set; }

            public int Key2 { get; set; }

            public int Key1 { get; set; }
        }

        private sealed class Mapper : IDaoMapper<SimpleEntity, DerivedDto>, IDaoMapper<SimpleEntity, StructDto>, IDaoMapper<CompositeEntity, ReversedKeyDto>
        {
            public DerivedDto ToDto(SimpleEntity entity) => new() { Key = entity.Key, Value = entity.Value };

            StructDto IDaoMapper<SimpleEntity, StructDto>.ToDto(SimpleEntity entity) => new(entity.Key);

            public SimpleEntity ToEntity(StructDto dto) => new() { Key = dto.Key };

            public SimpleEntity ToEntity(DerivedDto dto) => new() { Key = dto.Key, Value = dto.Value };

            public ReversedKeyDto ToDto(CompositeEntity entity) => new() { Key1 = entity.Key1, Key2 = entity.Key2, Value = entity.Value };

            public CompositeEntity ToEntity(ReversedKeyDto dto) => new() { Key1 = dto.Key1, Key2 = dto.Key2, Value = dto.Value };
        }
    }
}
