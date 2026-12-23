using System.Reflection;
using Microsoft.Extensions.Configuration;

namespace Musify.Native.App
{
    public static class AppConfiguration
    {
        const string SettingsResourceName = "Musify.Settings.json";

        const string LocalSettingsFileName = "Musify.Settings.Local.json";

        const string EnvironmentVariablePrefix = "MUSIFY_";

        public static IConfiguration Build()
        {
            using var settings = Assembly.GetExecutingAssembly().GetManifestResourceStream(SettingsResourceName)
                ?? throw new InvalidOperationException($"The embedded resource {SettingsResourceName} is missing.");

            return new ConfigurationBuilder()
                .AddJsonStream(settings)
                .AddJsonFile(Path.Combine(AppContext.BaseDirectory, LocalSettingsFileName), optional: true)
                .AddEnvironmentVariables(EnvironmentVariablePrefix)
                .Build();
        }
    }
}
