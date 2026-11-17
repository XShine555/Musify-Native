using System.Text.Json;
using Native.Core.Services;
using Native.Core.Auth;

namespace Native.Tests;

internal static class AuthConfigChecks
{
    public static void Run()
    {
        var keys = new[]
        {
            "MUSIFY_OIDC_ISSUER", "MUSIFY_OIDC_CLIENT_ID", "MUSIFY_OIDC_REDIRECT_URI",
            "MUSIFY_OIDC_ALLOW_INSECURE_HTTP", "MUSIFY_OIDC_SCOPE"
        };
        var previousValues = keys.ToDictionary(key => key, Environment.GetEnvironmentVariable);
        try
        {
            foreach (var key in keys) Environment.SetEnvironmentVariable(key, null);
            Assert(NativeConfiguration.GetValue("MUSIFY_OIDC_SCOPE", "oidcScope") == "openid profile email offline_access",
                "Core reads the embedded settings fallback");
            Environment.SetEnvironmentVariable("MUSIFY_OIDC_SCOPE", "  openid custom  ");
            Assert(NativeConfiguration.GetValue("MUSIFY_OIDC_SCOPE", "oidcScope") == "openid custom",
                "Environment configuration overrides the embedded fallback");
            Environment.SetEnvironmentVariable("MUSIFY_OIDC_SCOPE", null);
            Assert(NativeAuthOptions.FromEnvironment() is null, "Missing OIDC configuration stays unconfigured");

            Configure("http://host.docker.internal:8088/realms/musify", "http://127.0.0.1:56618/callback", null);
            AssertThrows<InvalidOperationException>(() => NativeAuthOptions.FromEnvironment(), "Non-loopback HTTP issuer is rejected by default");

            Environment.SetEnvironmentVariable("MUSIFY_OIDC_ALLOW_INSECURE_HTTP", "true");
            var optedIn = NativeAuthOptions.FromEnvironment()!;
            Assert(optedIn.AllowInsecureHttp && optedIn.Issuer.Scheme == Uri.UriSchemeHttp,
                "Explicit opt-in accepts the HTTP Docker alias issuer");

            Configure("http://127.0.0.1:8088/realms/musify", "http://127.0.0.1:56618/callback", null);
            Assert(NativeAuthOptions.FromEnvironment() is { AllowInsecureHttp: false }, "Loopback HTTP issuer remains available without opt-in");

            Configure("ftp://host.docker.internal:8088/realms/musify", "http://127.0.0.1:56618/callback", "true");
            AssertThrows<InvalidOperationException>(() => NativeAuthOptions.FromEnvironment(), "Opt-in does not permit unsupported issuer schemes");

            Configure("http://user:secret@host.docker.internal:8088/realms/musify", "http://127.0.0.1:56618/callback", "true");
            AssertThrows<InvalidOperationException>(() => NativeAuthOptions.FromEnvironment(), "Issuer credentials remain forbidden");

            Configure("http://host.docker.internal:8088/realms/musify", "http://user:secret@127.0.0.1:56618/callback", "true");
            AssertThrows<InvalidOperationException>(() => NativeAuthOptions.FromEnvironment(), "Redirect credentials remain forbidden");

            Configure("http://host.docker.internal:8088/realms/musify", "http://192.168.1.9:56618/callback", "true");
            AssertThrows<InvalidOperationException>(() => NativeAuthOptions.FromEnvironment(), "HTTP opt-in does not weaken redirect validation");

            Configure("http://host.docker.internal:8088/realms/musify", "http://127.0.0.1:56618/callback", "yes");
            AssertThrows<InvalidOperationException>(() => NativeAuthOptions.FromEnvironment(), "Malformed HTTP opt-in configuration is rejected");

            var dockerIssuer = new Uri("http://host.docker.internal:8088/realms/musify/");
            AssertEndpointAllowed("http://host.docker.internal:8088/authorize", dockerIssuer, true,
                "Opted-in HTTP discovery endpoint on the configured authority is accepted");
            AssertEndpointRejected("http://auth.other.test:8088/authorize", dockerIssuer, true,
                "Opted-in HTTP discovery endpoint on a different authority is rejected");
            AssertEndpointRejected("http://127.0.0.1:8088/authorize", dockerIssuer, true,
                "Opt-in does not allow a mismatched loopback discovery authority");
            AssertEndpointRejected("http://auth.other.test:8088/authorize", dockerIssuer, false,
                "Non-loopback HTTP discovery endpoint is rejected without opt-in");
            AssertEndpointAllowed("http://127.0.0.1:8088/authorize", dockerIssuer, false,
                "Loopback HTTP discovery endpoint retains existing allowance");
            AssertEndpointRejected("http://user:secret@host.docker.internal:8088/authorize", dockerIssuer, true,
                "Discovery endpoint credentials are rejected");
            AssertEndpointRejected("ftp://host.docker.internal:8088/authorize", dockerIssuer, true,
                "Unsupported discovery endpoint schemes are rejected");
            AssertEndpointAllowed("https://auth.other.test/authorize", dockerIssuer, true,
                "HTTPS discovery endpoint may use a separate authority");
        }
        finally
        {
            foreach (var (key, value) in previousValues) Environment.SetEnvironmentVariable(key, value);
        }
    }

    private static void Configure(string issuer, string redirect, string? allowInsecureHttp)
    {
        Environment.SetEnvironmentVariable("MUSIFY_OIDC_ISSUER", issuer);
        Environment.SetEnvironmentVariable("MUSIFY_OIDC_CLIENT_ID", "native-test-client");
        Environment.SetEnvironmentVariable("MUSIFY_OIDC_REDIRECT_URI", redirect);
        Environment.SetEnvironmentVariable("MUSIFY_OIDC_ALLOW_INSECURE_HTTP", allowInsecureHttp);
    }

    private static void AssertEndpointAllowed(string value, Uri issuer, bool allowInsecureHttp, string message)
    {
        using var document = EndpointDocument(value);
        _ = OidcDiscovery.ReadEndpoint(document.RootElement, "authorization_endpoint", issuer, allowInsecureHttp);
        Assert(true, message);
    }

    private static void AssertEndpointRejected(string value, Uri issuer, bool allowInsecureHttp, string message)
    {
        using var document = EndpointDocument(value);
        AssertThrows<InvalidDataException>(
            () => OidcDiscovery.ReadEndpoint(document.RootElement, "authorization_endpoint", issuer, allowInsecureHttp), message);
    }

    private static JsonDocument EndpointDocument(string value)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("authorization_endpoint", value);
            writer.WriteEndObject();
        }
        return JsonDocument.Parse(stream.ToArray());
    }

    private static void AssertThrows<TException>(Action action, string message) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            Assert(true, message);
            return;
        }

        throw new Exception("Failed: " + message);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception("Failed: " + message);
        Console.WriteLine("PASS: " + message);
    }
}
