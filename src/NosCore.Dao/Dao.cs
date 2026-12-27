//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NosCore.Dao.Extensions;
using NosCore.Dao.Interfaces;
using NosCore.Dao.Resource;
using NosCore.Shared.I18N;

namespace NosCore.Dao
{
    /// <summary>
    /// Generic data access object implementation for CRUD operations.
    /// </summary>
    /// <typeparam name="TEntity">The entity type</typeparam>
    /// <typeparam name="TDto">The DTO type</typeparam>
    /// <typeparam name="TPk">The primary key type</typeparam>
    public class Dao<TEntity, TDto, TPk> : IDao<TDto, TPk>
    where TEntity : class
    where TPk : struct
    {
        private readonly ILogger<Dao<TEntity, TDto, TPk>> _logger;
        private readonly ILogLanguageLocalizer<LogLanguageKey> _logLanguage;
        private readonly PropertyInfo[] _primaryKey;
        private PropertyInfo[]? _entityKey;
        private readonly Func<DbContext> _dbContextBuilder;
        private readonly IDaoMapper<TEntity, TDto> _mapper;
        private readonly DaoQueryProvider<TEntity, TDto> _query;

        /// <summary>
        /// Initializes a new instance of the Dao class.
        /// </summary>
        /// <param name="logger">The logger instance</param>
        /// <param name="logLanguage">The localizer for this library's log messages</param>
        /// <param name="dbContextBuilder">The database context factory</param>
        /// <param name="mapper">Converts between the entity and its DTO, including every type of a hierarchy</param>
        public Dao(ILogger<Dao<TEntity, TDto, TPk>> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, Func<DbContext> dbContextBuilder, IDaoMapper<TEntity, TDto> mapper)
        {
            _logger = logger;
            _logLanguage = logLanguage;
            _dbContextBuilder = dbContextBuilder;
            _mapper = mapper;
            _query = new DaoQueryProvider<TEntity, TDto>(dbContextBuilder, ToDto);
            var ambientContext = AmbientDbContext.Current;
            using var ownedContext = ambientContext == null ? _dbContextBuilder() : null;
            var model = (ambientContext ?? ownedContext ?? throw new InvalidOperationException()).Model;
            var keyProperties = model.FindEntityType(typeof(TEntity))?.FindPrimaryKey()?.Properties.ToList() ?? [];
            var entityKey = keyProperties.ToDictionary(x => x.Name, x => x.ClrType);
            // In the entity's order, which is the one FindAsync and a composite TPk are read in.
            var key = typeof(TDto).GetProperties().Where(s => entityKey.ContainsKey(s.Name))
                .OrderBy(s => keyProperties.FindIndex(x => x.Name == s.Name)).ToArray();
            _primaryKey = key.Any() ? key : throw new KeyNotFoundException();
            // Only a key the entity exposes is matched and written back, so only that one has to agree.
            var mismatch = key.FirstOrDefault(part => typeof(TEntity).GetProperty(part.Name) != null
                && !SameKeyType(part.PropertyType, entityKey[part.Name]));
            if (mismatch != null)
            {
                throw new InvalidOperationException(
                    $"{typeof(TDto).Name}.{mismatch.Name} is {mismatch.PropertyType} but {typeof(TEntity).Name} keys it as {entityKey[mismatch.Name]}; a DTO must declare its key with its entity's key type.");
            }
        }

        // Keys are compared and written back as they are, never converted.
        private static bool SameKeyType(Type dtoType, Type entityType)
        {
            return (Nullable.GetUnderlyingType(dtoType) ?? dtoType) == (Nullable.GetUnderlyingType(entityType) ?? entityType);
        }

        // A failure is logged with the keys involved and, inside a DaoTransactionScope,
        // dooms the scope so it cannot commit the operations that did succeed around it.
        private async Task<T> TryRunAsync<T>(Func<DbContext, Task<T>> operation, T failureResult, string operationName, Func<object?> keys)
        {
            try
            {
                using var lease = await AmbientDbContext.LeaseAsync(_dbContextBuilder);
                try
                {
                    return await operation(lease.Context);
                }
                catch (Exception e)
                {
                    lease.Fail(e);
                    throw;
                }
            }
            catch (Exception e)
            {
                _logger.LogError(e, _logLanguage[LogLanguageKey.OPERATION_FAILED], operationName, typeof(TEntity).Name, SafeKeys(keys));
                return failureResult;
            }
        }

        // The keys are read from the same input that just failed, so reading them can fail too.
        private static object? SafeKeys(Func<object?> keys)
        {
            try
            {
                return keys();
            }
            catch (Exception)
            {
                return "<unavailable>";
            }
        }

        private object?[] KeyOf(TDto dto)
        {
            return _primaryKey.Select(primaryKey => primaryKey.GetValue(dto, null)).ToArray();
        }

        private static string FormatKeys(IEnumerable<object?[]> keys)
        {
            return string.Join(", ", keys.Select(key => key.Length == 1 ? $"{key[0]}" : $"({string.Join(", ", key)})"));
        }

        // A key made only of CLR defaults (0, Guid.Empty, null) asks the database for one:
        // several such rows in one batch are distinct inserts, not duplicates.
        private static bool IsDefaultKey(IEnumerable<object?> keyValues)
        {
            return keyValues.All(value => value == null
                || (value.GetType().IsValueType && value.Equals(Activator.CreateInstance(value.GetType()))));
        }

        /// <inheritdoc />
        public Task<TDto?> TryInsertOrUpdateAsync(TDto dto)
        {
            return TryRunAsync<TDto?>(async context =>
            {
                var entity = ToEntity(dto);
                var dbset = context.Set<TEntity>();
                var value = KeyOf(dto);
                var entityfound = await (value.Length > 1 ? dbset.FindAsync(value) : dbset.FindAsync(value.First()));
                if (entityfound != null)
                {
                    context.Entry(entityfound).CurrentValues.SetValues(entity);
                }

                var added = value.Any(val => val == null) || entityfound == null;
                if (added)
                {
                    dbset.Add(entity ?? throw new InvalidOperationException());
                }

                await context.SaveChangesAsync();
                if (added)
                {
                    WriteBackKey(entity, dto);
                }

                return ToDto(entity);
            }, default, nameof(TryInsertOrUpdateAsync), () => dto == null ? null : FormatKeys(new[] { KeyOf(dto) }));
        }

        /// <inheritdoc />
        public async Task<bool> TryInsertOrUpdateAsync(IEnumerable<TDto> dtos)
        {
            List<TDto> enumerable;
            try
            {
                enumerable = dtos.ToList();
            }
            catch (Exception e)
            {
                AmbientDbContext.Fail(e);
                _logger.LogError(e, _logLanguage[LogLanguageKey.BATCH_FAILED], nameof(TryInsertOrUpdateAsync), typeof(TEntity).Name);
                return false;
            }

            if (enumerable.Count == 0)
            {
                return true;
            }

            return await TryRunAsync(async context =>
            {
                var dbset = context.Set<TEntity>();
                var pairs = enumerable.Select(dto => (Dto: dto, Entity: ToEntity(dto))).ToList();
                var existing = _primaryKey.Length > 1
                    ? FindAllAsync(dbset, enumerable.Select(dto => _primaryKey.Select(part => part.GetValue(dto, null))).ToArray())
                    : FindAllAsync(dbset, enumerable.Select(dto => _primaryKey[0].GetValue(dto, null) is TPk pk ? pk : throw new InvalidOperationException()).ToArray());
                var entityfounds = (await existing)
                    .ToDictionary(s => EntityKey.Select(part => part.GetValue(s, null)).GetTuple(), x => x);

                var entitytoadd = new List<(TDto Dto, TEntity Entity)>();
                var pendingByKey = new Dictionary<ITuple, int>();
                foreach (var pair in pairs)
                {
                    var keyValues = EntityKey.Select(part => part.GetValue(pair.Entity, null)).ToArray();
                    var key = keyValues.GetTuple();
                    if (entityfounds.TryGetValue(key, out var entityfound))
                    {
                        context.Entry(entityfound).CurrentValues.SetValues(pair.Entity);
                        continue;
                    }

                    // The same key twice in one batch: last one wins, as it would with two
                    // successive single upserts, instead of failing the whole batch.
                    if (!IsDefaultKey(keyValues) && pendingByKey.TryGetValue(key, out var index))
                    {
                        entitytoadd[index] = pair;
                        continue;
                    }

                    pendingByKey[key] = entitytoadd.Count;
                    entitytoadd.Add(pair);
                }

                dbset.AddRange(entitytoadd.Select(pair => pair.Entity));

                await context.SaveChangesAsync();

                foreach (var (dto, entity) in entitytoadd)
                {
                    WriteBackKey(entity, dto);
                }

                return true;
            }, false, nameof(TryInsertOrUpdateAsync), () => FormatKeys(enumerable.Select(KeyOf)));
        }

        /// <inheritdoc />
        public async Task<IEnumerable<TDto>?> TryDeleteAsync(IEnumerable<TPk> dtokeys)
        {
            TPk[] keys;
            try
            {
                keys = dtokeys.ToArray();
            }
            catch (Exception e)
            {
                AmbientDbContext.Fail(e);
                _logger.LogError(e, _logLanguage[LogLanguageKey.BATCH_FAILED], nameof(TryDeleteAsync), typeof(TEntity).Name);
                return null;
            }

            if (keys.Length == 0)
            {
                return [];
            }

            return await TryRunAsync<IEnumerable<TDto>?>(async context =>
            {
                var dbset = context.Set<TEntity>();
                var toDelete = await FindAllAsync(dbset, keys);
                var deletedDto = toDelete.Select(ToDto).ToList();
                dbset.RemoveRange(toDelete);
                await context.SaveChangesAsync();
                return deletedDto;
            }, null, nameof(TryDeleteAsync), () => string.Join(", ", keys));
        }

        /// <inheritdoc />
        public Task<TDto?> TryDeleteAsync(TPk dtokey)
        {
            return TryRunAsync(async context =>
            {
                TDto? deletedDto = default;
                var dbset = context.Set<TEntity>();
                var key = dtokey is ITuple keyArray ? keyArray
                    .GetType()
                    .GetFields()
                    .Select(property => property.GetValue(keyArray))
                    .ToArray() : new object[] { dtokey };
                var entityfound = await dbset.FindAsync(key);

                if (entityfound != null)
                {
                    deletedDto = ToDto(entityfound);
                    dbset.Remove(entityfound);
                }

                await context.SaveChangesAsync();
                return deletedDto;
            }, default, nameof(TryDeleteAsync), () => dtokey);
        }

        /// <inheritdoc />
        public async Task<TDto?> FirstOrDefaultAsync(Expression<Func<TDto, bool>> predicate)
        {
            using var lease = await AmbientDbContext.LeaseAsync(_dbContextBuilder);
            var context = lease.Context;
            var ent = await context.Set<TEntity>().FirstOrDefaultAsync(predicate.ReplaceParameter<TDto, TEntity>());
            return ent == null ? default : ToDto(ent);
        }

        /// <inheritdoc />
        public IEnumerable<TDto> LoadAll()
        {
            return Materialize(entities => entities).Select(ToDto);
        }

        /// <inheritdoc />
        public Task<List<TDto>> LoadAllAsync()
        {
            return MaterializeAsync(entities => entities);
        }

        /// <inheritdoc />
        public IQueryable<TDto> Where(Expression<Func<TDto, bool>> predicate)
        {
            return _query.Root.Where(predicate);
        }

        // A composite lookup has one condition per key, and a database only takes so many in one query.
        private const int CompositeKeysPerQuery = 256;

        private async Task<IReadOnlyCollection<TEntity>> FindAllAsync<TKey>(DbSet<TEntity> dbSet, TKey[] keys)
        {
            if (_primaryKey.Length == 1)
            {
                return await dbSet.FindAll(EntityKey, keys).ToListAsync();
            }

            // A key asked for twice may be read by two queries.
            var found = new Dictionary<ITuple, TEntity>();
            foreach (var chunk in keys.Chunk(CompositeKeysPerQuery))
            {
                foreach (var entity in await dbSet.FindAll(EntityKey, chunk).ToListAsync())
                {
                    found.TryAdd(EntityKey.Select(part => part.GetValue(entity, null)).GetTuple(), entity);
                }
            }

            return found.Values;
        }

        // The rows are only mapped to DTOs, so tracking them would cost the identity lookups for nothing
        // and leave them in a transaction scope's context.
        private List<TEntity> Materialize(Func<IQueryable<TEntity>, IQueryable<TEntity>> query)
        {
            using var lease = AmbientDbContext.LeaseSync(_dbContextBuilder);
            return query(lease.Context.Set<TEntity>().AsNoTracking()).ToList();
        }

        // The lease is held until the rows are read, so a scope's context is never queried
        // while another operation is using it, and released before mapping so a mapper may query too.
        private async Task<List<TDto>> MaterializeAsync(Func<IQueryable<TEntity>, IQueryable<TEntity>> query)
        {
            List<TEntity> entities;
            using (var lease = await AmbientDbContext.LeaseAsync(_dbContextBuilder))
            {
                entities = await query(lease.Context.Set<TEntity>().AsNoTracking()).ToListAsync();
            }

            return entities.ConvertAll(ToDto);
        }

        // A row the database keyed on insert is otherwise written again as a new row by the next upsert of the same DTO.
        // Resolved on first use so a model whose key has no public entity property can still read and delete by id.
        private PropertyInfo[] EntityKey => _entityKey ??=
            _primaryKey.Select(part => typeof(TEntity).GetProperty(part.Name) ?? throw new KeyNotFoundException(part.Name)).ToArray();

        private void WriteBackKey(TEntity entity, TDto dto)
        {
            for (var i = 0; i < _primaryKey.Length; i++)
            {
                if (_primaryKey[i].CanWrite)
                {
                    _primaryKey[i].SetValue(dto, EntityKey[i].GetValue(entity));
                }
            }
        }

        private TDto ToDto(TEntity ent) => _mapper.ToDto(ent);

        private TEntity ToEntity(TDto dto) => _mapper.ToEntity(dto);
    }
}
