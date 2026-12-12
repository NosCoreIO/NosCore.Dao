//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

namespace NosCore.Dao.Interfaces
{
    /// <summary>
    /// Converts between an entity and its DTO for a <see cref="Dao{TEntity, TDto, TPk}"/>.
    /// </summary>
    /// <remarks>
    /// For a table-per-hierarchy entity, <typeparamref name="TEntity"/> is the base entity and
    /// <typeparamref name="TDto"/> the DTO interface: the mapper picks the concrete type from the runtime type
    /// of the value it is given.
    /// </remarks>
    /// <typeparam name="TEntity">The entity type</typeparam>
    /// <typeparam name="TDto">The DTO type</typeparam>
    public interface IDaoMapper<TEntity, TDto>
    {
        /// <summary>
        /// Builds the DTO of an entity read from the database.
        /// </summary>
        /// <param name="entity">The entity</param>
        /// <returns>A new DTO</returns>
        TDto ToDto(TEntity entity);

        /// <summary>
        /// Builds the entity to write for a DTO.
        /// </summary>
        /// <param name="dto">The DTO</param>
        /// <returns>A new entity</returns>
        TEntity ToEntity(TDto dto);
    }
}
