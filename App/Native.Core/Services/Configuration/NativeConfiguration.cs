using System.Reflection;
using System.Text.Json;

namespace Native.Core.Services.Configuration
{
    public static class NativeConfiguration
    {
        private const string SettingsResourceSuffix = ".musify.settings.json";

        private static readonly Lazy<JsonDocument?> Settings = new(LoadSettings);

        public static string? GetValue(string environmentVariable, string settingName)
        {
            var environmentValue = Environment.GetEnvironmentVariable(environmentVariable);
            if (!string.IsNullOrWhiteSpace(environmentValue))
            {
                return environmentValue.Trim();
            }

            var root = Settings.Value?.RootElement;
            if (root == null
                || !root.Value.TryGetProperty(settingName, out var setting)
                || setting.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            var configuredValue = setting.GetString();
            return string.IsNullOrWhiteSpace(configuredValue) ? null : configuredValue.Trim();
        }

        private static JsonDocument? LoadSettings()
        {
            var assembly = Assembly.GetExecutingAssembly();
            var resourceName = assembly.GetManifestResourceNames()
                .FirstOrDefault(name => name.EndsWith(SettingsResourceSuffix, StringComparison.OrdinalIgnoreCase));
            if (resourceName == null)
            {
                return null;
            }

            using var stream = assembly.GetManifestResourceStream(resourceName);
            return stream == null ? null : JsonDocument.Parse(stream);
        }
    }
}
