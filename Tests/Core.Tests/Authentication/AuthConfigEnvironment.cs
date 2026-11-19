namespace Musify.Native.Core.Tests.Authentication
{
    // Process environment variables are shared, so each configuration test captures and restores them.
    sealed class AuthConfigEnvironment : IDisposable
    {
        static readonly string[] _keys =
        [
            "MUSIFY_OIDC_ISSUER", "MUSIFY_OIDC_CLIENT_ID", "MUSIFY_OIDC_REDIRECT_URI",
            "MUSIFY_OIDC_ALLOW_INSECURE_HTTP", "MUSIFY_OIDC_SCOPE"
        ];

        readonly Dictionary<string, string?> _previousValues =
            _keys.ToDictionary(key => key, Environment.GetEnvironmentVariable);

        AuthConfigEnvironment()
        {
            foreach (var key in _keys)
                Environment.SetEnvironmentVariable(key, null);
        }

        public static AuthConfigEnvironment Capture() => new AuthConfigEnvironment();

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
