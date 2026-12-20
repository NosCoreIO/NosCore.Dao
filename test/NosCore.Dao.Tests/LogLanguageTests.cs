//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Shared.I18N;

namespace NosCore.Dao.Tests
{
    [TestClass]
    public class LogLanguageTests
    {
        [TestMethod]
        public void EveryLogKeyHasAnEnglishText()
        {
            CollectionAssert.AreEqual(new object[0], I18NTestHelpers.GetKeysWithMissingTranslations(TestLogLanguage.Instance).Cast<object>().ToArray());
        }
    }
}
