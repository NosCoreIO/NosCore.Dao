//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using NosCore.Dao.Interfaces;
using NosCore.Dao.Tests.Database.Entities.CompositeEntities;
using NosCore.Dao.Tests.Database.Entities.CompositeTphEntities;
using NosCore.Dao.Tests.Database.Entities.SimpleEntities;
using NosCore.Dao.Tests.Database.Entities.TphEntities;
using NosCore.Dao.Tests.TestsModels.CompositeModels;
using NosCore.Dao.Tests.TestsModels.CompositeTphModels;
using NosCore.Dao.Tests.TestsModels.SimpleModels;
using NosCore.Dao.Tests.TestsModels.TphModels;
using Riok.Mapperly.Abstractions;

namespace NosCore.Dao.Tests
{
    [Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Source)]
    public partial class TestMapper :
        IDaoMapper<SimpleEntity, SimpleDto>,
        IDaoMapper<SimpleWithFkEntity, SimpleWithFkDto>,
        IDaoMapper<CompositeEntity, CompositeDto>,
        IDaoMapper<TphBaseEntity, ITphDto>,
        IDaoMapper<CompositeTphBaseEntity, ICompositeTphDto>
    {
        public static readonly TestMapper Instance = new();

        [MapperRequiredMapping(RequiredMappingStrategy.Target)]
        public partial SimpleDto ToDto(SimpleEntity entity);

        public partial SimpleEntity ToEntity(SimpleDto dto);

        [MapperRequiredMapping(RequiredMappingStrategy.Target)]
        public partial SimpleWithFkDto ToDto(SimpleWithFkEntity entity);

        public partial SimpleWithFkEntity ToEntity(SimpleWithFkDto dto);

        public partial CompositeDto ToDto(CompositeEntity entity);

        public partial CompositeEntity ToEntity(CompositeDto dto);

        [MapDerivedType<Tph1Entity, Tph1Dto>]
        [MapDerivedType<Tph2Entity, Tph2Dto>]
        [MapDerivedType<TphBaseEntity, TphBaseDto>]
        public partial ITphDto ToDto(TphBaseEntity entity);

        [MapDerivedType<Tph1Dto, Tph1Entity>]
        [MapDerivedType<Tph2Dto, Tph2Entity>]
        [MapDerivedType<TphBaseDto, TphBaseEntity>]
        public partial TphBaseEntity ToEntity(ITphDto dto);

        [MapDerivedType<CompositeTph1Entity, CompositeTph1Dto>]
        [MapDerivedType<CompositeTph2Entity, CompositeTph2Dto>]
        [MapDerivedType<CompositeTphBaseEntity, CompositeTphBaseDto>]
        public partial ICompositeTphDto ToDto(CompositeTphBaseEntity entity);

        [MapDerivedType<CompositeTph1Dto, CompositeTph1Entity>]
        [MapDerivedType<CompositeTph2Dto, CompositeTph2Entity>]
        [MapDerivedType<CompositeTphBaseDto, CompositeTphBaseEntity>]
        public partial CompositeTphBaseEntity ToEntity(ICompositeTphDto dto);
    }
}
