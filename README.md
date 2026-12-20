<p align="center">
  <img width="200" alt="NosCore" src="icon.png"/>
</p>

<h1 align="center">NosCore.Dao</h1>

<p align="center">
  <a href="https://www.nuget.org/packages/NosCore.Dao/"><img alt="NuGet" src="https://img.shields.io/nuget/v/NosCore.Dao.svg?style=flat-square"/></a>
  <a href="https://github.com/NosCoreIO/NosCore.Dao/actions/workflows/dotnet.yml"><img alt="Build" src="https://github.com/NosCoreIO/NosCore.Dao/actions/workflows/dotnet.yml/badge.svg?branch=master"/></a>
  <a href="https://discord.gg/Eu3ETSw"><img alt="Discord" src="https://img.shields.io/badge/Discord-join-5865F2?style=flat-square&logo=discord&logoColor=white"/></a>
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/license-MIT-blue?style=flat-square"/></a>
</p>

A small data-access layer over Entity Framework Core: `IDao<TDto, TPk>` loads, finds, inserts, updates and deletes
DTOs, and converts them to and from their entities through an `IDaoMapper<TEntity, TDto>` you supply. It handles
simple and composite keys and table-per-hierarchy entities.

## Install

```bash
dotnet add package NosCore.Dao
```

## Usage

The mapper can be written by hand or generated, for example with [Mapperly](https://mapperly.riok.app/). For a
table-per-hierarchy entity it maps the base entity to the DTO interface and picks the concrete type itself:

```csharp
[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Source)]
public partial class EntityMapper :
    IDaoMapper<Item, ItemDto>,
    IDaoMapper<CompositeEntity, CompositeDto>,
    IDaoMapper<TphBaseEntity, ITphBaseDto>
{
    public partial ItemDto ToDto(Item entity);
    public partial Item ToEntity(ItemDto dto);

    public partial CompositeDto ToDto(CompositeEntity entity);
    public partial CompositeEntity ToEntity(CompositeDto dto);

    [MapDerivedType<Tph1Entity, Tph1Dto>]
    [MapDerivedType<Tph2Entity, Tph2Dto>]
    public partial ITphBaseDto ToDto(TphBaseEntity entity);

    [MapDerivedType<Tph1Dto, Tph1Entity>]
    [MapDerivedType<Tph2Dto, Tph2Entity>]
    public partial TphBaseEntity ToEntity(ITphBaseDto dto);
}
```

```csharp
var mapper = new EntityMapper();
// Registered for you by NosCore.Shared's AddI18NLogs; resolve it from the container.
var logLanguage = services.GetRequiredService<ILogLanguageLocalizer<NosCore.Dao.Resource.LogLanguageKey>>();

// Simple key
var items = new Dao<Item, ItemDto, int>(
    loggerFactory.CreateLogger<Dao<Item, ItemDto, int>>(), logLanguage, dbContextBuilder, mapper);

// Composite key
var links = new Dao<CompositeEntity, CompositeDto, (int, int)>(
    loggerFactory.CreateLogger<Dao<CompositeEntity, CompositeDto, (int, int)>>(), logLanguage, dbContextBuilder, mapper);

// Table per hierarchy
var instances = new Dao<TphBaseEntity, ITphBaseDto, int>(
    loggerFactory.CreateLogger<Dao<TphBaseEntity, ITphBaseDto, int>>(), logLanguage, dbContextBuilder, mapper);

var item = await items.FirstOrDefaultAsync(i => i.Id == id);
var swords = await items.Where(i => i.Name == "Sword").ToListAsync();
if (item != null)
{
    item.Name = "Renamed";
    // null when the write failed; the DAO has already logged why.
    var saved = await items.TryInsertOrUpdateAsync(item);
}
```

`dbContextBuilder` is a `Func<DbContext>`; each call opens its own context. When several writes must land together,
`DaoTransactionScope` wraps them in one transaction:

```csharp
await using var transaction = transactionScope.Begin();
await items.TryInsertOrUpdateAsync(newItem);
await links.TryDeleteAsync((1, 2));
await transaction.CommitAsync();
```

## Building

```bash
dotnet build
dotnet test
```

## Contributing

Questions, ideas and pull requests are welcome; most of the discussion happens on [Discord](https://discord.gg/Eu3ETSw).
Any editor that handles .NET 11 works: `dotnet build` and `dotnet test` run on Windows, Linux and macOS.
In Visual Studio, [Roslynator](https://github.com/dotnet/roslynator) and
[ReSharper](https://www.jetbrains.com/resharper/) help keep to the code style.

## Supporting NosCore

NosCore is a spare-time open source project. Sponsoring buys time spent on the emulator and the packages around it,
and gives the **Supporter** role on Discord.

<p>
  <a href="https://github.com/sponsors/0Lucifer0"><img alt="Sponsor on GitHub" src="https://img.shields.io/badge/GitHub-sponsor-EA4AAA?style=for-the-badge&logo=githubsponsors&logoColor=white"/></a>
  <a href="https://ko-fi.com/A3562BQV"><img alt="Support on Ko-fi" src="https://img.shields.io/badge/Ko--fi-support-FF5E5B?style=for-the-badge&logo=kofi&logoColor=white"/></a>
  <a href="https://www.patreon.com/bePatron?u=6503887"><img alt="Become a patron" src="https://img.shields.io/badge/Patreon-become_a_patron-F96854?style=for-the-badge&logo=patreon&logoColor=white"/></a>
</p>

Thanks to [Navicat](https://www.navicat.com) for supporting the project.

<a href="https://www.navicat.com"><img height="60" alt="Navicat" src="https://user-images.githubusercontent.com/35202750/207230064-dcf23adc-9e96-4481-9a53-cd212f5bd60e.png"/></a>

## Legal

NosCore is an independent, unofficial project for educational use. It is not affiliated with, authorized, maintained,
sponsored or endorsed by Gameforge or any of its affiliates; NosTale is a trademark of Gameforge. Using it may be
against the terms of service of NosTale servers.

Released under the [MIT License](LICENSE).
