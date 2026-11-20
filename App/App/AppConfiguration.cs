using System.Reflection;
using Microsoft.Extensions.Configuration;

namespace Musify.Native.App
{
    public static class AppConfiguration
    {
        const string SettingsResourceName = "Musify.Settings.json";

        const string EnvironmentVariablePrefix = "MUSIFY_";

        // Nested keys use a double underscore, for example MUSIFY_Api__BaseAddress.
        public static IConfiguration Build()
        {
            using var settings = Assembly.GetExecutingAssembly().GetManifestResourceStream(SettingsResourceName)
                ?? throw new InvalidOperationException($"The embedded resource {SettingsResourceName} is missing.");

            return new ConfigurationBuilder()
                .AddJsonStream(settings)
                .AddEnvironmentVariables(EnvironmentVariablePrefix)
                .Build();
        }
    }
}
