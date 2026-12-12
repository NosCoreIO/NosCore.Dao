//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using System.Threading.Tasks;

namespace NosCore.Dao.Tests
{
    [TestClass]
    public class DaoWriteExtensionsTests
    {
        [TestMethod]
        public async Task AWrittenRowIsReturned()
        {
            Assert.AreEqual("row", await Task.FromResult<string?>("row").OrThrowAsync());
        }

        [TestMethod]
        public async Task ARowTypedAsNeverNullIsReturned()
        {
            Assert.AreEqual("row", await Task.FromResult("row").OrThrowAsync());
        }

        [TestMethod]
        public async Task AMissingRowThrows()
        {
            await Assert.ThrowsExactlyAsync<DaoWriteFailedException>(() => Task.FromResult<string?>(null).OrThrowAsync());
        }

        [TestMethod]
        public async Task ASucceededWriteDoesNotThrow()
        {
            await Task.FromResult(true).OrThrowAsync();
        }

        [TestMethod]
        public async Task AFailedWriteThrows()
        {
            await Assert.ThrowsExactlyAsync<DaoWriteFailedException>(() => Task.FromResult(false).OrThrowAsync());
        }
    }
}
