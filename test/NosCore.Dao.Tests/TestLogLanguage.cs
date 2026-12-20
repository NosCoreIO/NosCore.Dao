//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NosCore.Dao.Resource;
using NosCore.Shared.I18N;

namespace NosCore.Dao.Tests
{
    public static class TestLogLanguage
    {
        public static ILogLanguageLocalizer<LogLanguageKey> Instance { get; } =
            new LogLanguageLocalizer<LogLanguageKey, LocalizedResources>(new StringLocalizer<LocalizedResources>(
                new ResourceManagerStringLocalizerFactory(Options.Create(new LocalizationOptions()), NullLoggerFactory.Instance)));
    }
}
