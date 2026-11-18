namespace Native.Core.Tests.Authentication
{
    // Process environment variables are shared, so each configuration test captures and restores them.
    internal sealed class AuthConfigEnvironment : IDisposable
    {
        private static readonly string[] Keys =
        [
            "MUSIFY_OIDC_ISSUER", "MUSIFY_OIDC_CLIENT_ID", "MUSIFY_OIDC_REDIRECT_URI",
            "MUSIFY_OIDC_ALLOW_INSECURE_HTTP", "MUSIFY_OIDC_SCOPE"
        ];

        private readonly Dictionary<string, string?> _previousValues =
            Keys.ToDictionary(key => key, Environment.GetEnvironmentVariable);

        private AuthConfigEnvironment()
        {
            foreach (var key in Keys)
                Environment.SetEnvironmentVariable(key, null);
        }

        public static AuthConfigEnvironment Capture() => new();

        public static void Set(string key, string? value) => Environment.SetEnvironmentVariable(key, value);

        public static void Configure(string issuer, string redirect, string? allowInsecureHttp)
        {
            Set("MUSIFY_OIDC_ISSUER", issuer);
            Set("MUSIFY_OIDC_CLIENT_ID", "native-test-client");
            Set("MUSIFY_OIDC_REDIRECT_URI", redirect);
            Set("MUSIFY_OIDC_ALLOW_INSECURE_HTTP", allowInsecureHttp);
        }

        public void Dispose()
        {
            foreach (var (key, value) in _previousValues)
                Environment.SetEnvironmentVariable(key, value);
        }
    }
}
