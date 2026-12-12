//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using System;
using System.Threading.Tasks;

namespace NosCore.Dao
{
    /// <summary>
    /// A failed DAO write is logged with its cause and reported only through its result. These turn that
    /// result into an exception for a caller that cannot carry on without the row.
    /// </summary>
    public static class DaoWriteExtensions
    {
        /// <summary>
        /// Returns the written row, or throws when the write returned <c>null</c>. Unconstrained so it also takes
        /// the <c>Task&lt;TDto&gt;</c> of a single upsert, which is <c>null</c> on failure.
        /// </summary>
        public static async Task<T> OrThrowAsync<T>(this Task<T> write) =>
            await write ?? throw new DaoWriteFailedException();

        /// <summary>Throws when the write returned <c>false</c>.</summary>
        public static async Task OrThrowAsync(this Task<bool> write)
        {
            if (!await write)
            {
                throw new DaoWriteFailedException();
            }
        }
    }

    /// <summary>A DAO write failed; the DAO already logged its cause.</summary>
    public sealed class DaoWriteFailedException() : Exception("A database write failed; the DAO logged its cause.");
}
