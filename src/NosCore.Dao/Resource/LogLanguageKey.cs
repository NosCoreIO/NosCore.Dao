//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

namespace NosCore.Dao.Resource
{
    /// <summary>
    /// Keys of the log messages this library writes.
    /// </summary>
    public enum LogLanguageKey
    {
        /// <summary>
        /// A read or write on one entity type failed for the given keys.
        /// </summary>
        OPERATION_FAILED,

        /// <summary>
        /// A batch write could not even read its input.
        /// </summary>
        BATCH_FAILED
    }
}
