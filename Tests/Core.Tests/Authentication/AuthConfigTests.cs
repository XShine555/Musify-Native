using Microsoft.Extensions.Options;
using Musify.Native.Core.Auth;
using Musify.Native.Core.Services.Authentication;

namespace Musify.Native.Core.Tests.Authentication
{
    public sealed class AuthConfigTests
    {
        const string DockerIssuer = "http://host.docker.internal:8088/realms/musify/";

        const string LoopbackRedirect = "http://127.0.0.1:56618/callback";

        static NativeAuthOptions CreateOptions(string issuer, string redirect, bool allowInsecureHttp) =>
            new NativeAuthOptions
            {
                Issuer = new Uri(issuer, UriKind.RelativeOrAbsolute),
                ClientId = "native-test-client",
                RedirectUri = new Uri(redirect, UriKind.RelativeOrAbsolute),
                AllowInsecureHttp = allowInsecureHttp
            };

        static OidcDiscovery CreateDiscovery(bool allowInsecureHttp) =>
            new OidcDiscovery(
                new HttpClient(),
                CreateOptions(DockerIssuer, LoopbackRedirect, allowInsecureHttp));

        static ValidateOptionsResult Validate(string issuer, string redirect, bool allowInsecureHttp) =>
            new NativeAuthOptionsValidator().Validate(name: null, CreateOptions(issuer, redirect, allowInsecureHttp));

        [Fact(DisplayName = "Scope defaults to the standard OIDC scopes")]
        public void ScopeDefaultsToTheStandardOidcScopes()
        {
            var options = CreateOptions("https://idp.test/", LoopbackRedirect, allowInsecureHttp: false);

            Assert.Equal("openid profile email offline_access", options.Scope);
        }

        [Fact(DisplayName = "Issuer gains a trailing slash before validation")]
        public void IssuerGainsTrailingSlash()
        {
            var options = CreateOptions("https://idp.test/realms/musify", LoopbackRedirect, allowInsecureHttp: false);

            options.EnsureIssuerTrailingSlash();

            Assert.Equal("https://idp.test/realms/musify/", options.Issuer.AbsoluteUri);
        }

        [Fact(DisplayName = "A complete HTTPS configuration with a custom-scheme redirect is valid")]
        public void CompleteHttpsConfigurationIsValid()
        {
            var result = Validate("https://idp.test/", "com.musify.app://oauth/callback", allowInsecureHttp: false);

            Assert.True(result.Succeeded);
        }

        [Fact(DisplayName = "Missing required settings are reported")]
        public void MissingRequiredSettingsAreReported()
        {
            var options = new NativeAuthOptions { Issuer = null!, ClientId = null!, RedirectUri = null! };

            var result = new NativeAuthOptionsValidator().Validate(name: null, options);

            Assert.True(result.Failed);
            Assert.Contains("Auth:Issuer", result.FailureMessage, StringComparison.Ordinal);
        }

        [Fact(DisplayName = "Non-loopback HTTP issuer is rejected by default")]
        public void NonLoopbackHttpIssuerIsRejectedByDefault()
        {
            var result = Validate("http://host.docker.internal:8088/realms/musify", LoopbackRedirect, false);

            Assert.True(result.Failed);
        }

        [Fact(DisplayName = "Explicit opt-in accepts the HTTP Docker alias issuer")]
        public void ExplicitOptInAcceptsHttpDockerAliasIssuer()
        {
            var result = Validate("http://host.docker.internal:8088/realms/musify", LoopbackRedirect, true);

            Assert.True(result.Succeeded);
        }

        [Fact(DisplayName = "Loopback HTTP issuer remains available without opt-in")]
        public void LoopbackHttpIssuerRemainsAvailableWithoutOptIn()
        {
            var result = Validate("http://127.0.0.1:8088/realms/musify", LoopbackRedirect, false);

            Assert.True(result.Succeeded);
        }

        [Fact(DisplayName = "Opt-in does not permit unsupported issuer schemes")]
        public void OptInDoesNotPermitUnsupportedIssuerSchemes()
        {
            var result = Validate("ftp://host.docker.internal:8088/realms/musify", LoopbackRedirect, true);

            Assert.True(result.Failed);
        }

        [Fact(DisplayName = "Issuer credentials remain forbidden")]
        public void IssuerCredentialsRemainForbidden()
        {
            var result = Validate("http://user:secret@host.docker.internal:8088/realms/musify", LoopbackRedirect, true);

            Assert.True(result.Failed);
            Assert.DoesNotContain("secret", result.FailureMessage, StringComparison.Ordinal);
        }

        [Fact(DisplayName = "Redirect credentials remain forbidden")]
        public void RedirectCredentialsRemainForbidden()
        {
            var result = Validate(
                "http://host.docker.internal:8088/realms/musify",
                "http://user:secret@127.0.0.1:56618/callback",
                true);

            Assert.True(result.Failed);
            Assert.DoesNotContain("secret", result.FailureMessage, StringComparison.Ordinal);
        }

        [Fact(DisplayName = "HTTP opt-in does not weaken redirect validation")]
        public void HttpOptInDoesNotWeakenRedirectValidation()
        {
            var result = Validate(
                "http://host.docker.internal:8088/realms/musify",
                "http://192.168.1.9:56618/callback",
                true);

            Assert.True(result.Failed);
        }

        [Fact(DisplayName = "A relative issuer is rejected")]
        public void RelativeIssuerIsRejected()
        {
            var result = Validate("idp.test/realms/musify", LoopbackRedirect, false);

            Assert.True(result.Failed);
        }

        [Fact(DisplayName = "Opted-in HTTP discovery endpoint on the configured authority is accepted")]
        public void OptedInDiscoveryEndpointOnConfiguredAuthorityIsAccepted()
        {
            using var document = OidcEndpointJson.Create("http://host.docker.internal:8088/authorize");

            var exception = Record.Exception(() => CreateDiscovery(true).ReadEndpoint(document.RootElement, "authorization_endpoint"));

            Assert.Null(exception);
        }

        [Fact(DisplayName = "Opted-in HTTP discovery endpoint on a different authority is rejected")]
        public void OptedInDiscoveryEndpointOnDifferentAuthorityIsRejected()
        {
            using var document = OidcEndpointJson.Create("http://auth.other.test:8088/authorize");

            Assert.Throws<InvalidDataException>(() => CreateDiscovery(true).ReadEndpoint(document.RootElement, "authorization_endpoint"));
        }

        [Fact(DisplayName = "Opt-in does not allow a mismatched loopback discovery authority")]
        public void OptInDoesNotAllowMismatchedLoopbackDiscoveryAuthority()
        {
            using var document = OidcEndpointJson.Create("http://127.0.0.1:8088/authorize");

            Assert.Throws<InvalidDataException>(() => CreateDiscovery(true).ReadEndpoint(document.RootElement, "authorization_endpoint"));
        }

        [Fact(DisplayName = "Non-loopback HTTP discovery endpoint is rejected without opt-in")]
        public void NonLoopbackHttpDiscoveryEndpointIsRejectedWithoutOptIn()
        {
            using var document = OidcEndpointJson.Create("http://auth.other.test:8088/authorize");

            Assert.Throws<InvalidDataException>(() => CreateDiscovery(false).ReadEndpoint(document.RootElement, "authorization_endpoint"));
        }

        [Fact(DisplayName = "Loopback HTTP discovery endpoint retains existing allowance")]
        public void LoopbackHttpDiscoveryEndpointRetainsExistingAllowance()
        {
            using var document = OidcEndpointJson.Create("http://127.0.0.1:8088/authorize");

            var exception = Record.Exception(() => CreateDiscovery(false).ReadEndpoint(document.RootElement, "authorization_endpoint"));

            Assert.Null(exception);
        }

        [Fact(DisplayName = "Discovery endpoint credentials are rejected")]
        public void DiscoveryEndpointCredentialsAreRejected()
        {
            using var document = OidcEndpointJson.Create("http://user:secret@host.docker.internal:8088/authorize");

            Assert.Throws<InvalidDataException>(() => CreateDiscovery(true).ReadEndpoint(document.RootElement, "authorization_endpoint"));
        }

        [Fact(DisplayName = "Unsupported discovery endpoint schemes are rejected")]
        public void UnsupportedDiscoveryEndpointSchemesAreRejected()
        {
            using var document = OidcEndpointJson.Create("ftp://host.docker.internal:8088/authorize");

            Assert.Throws<InvalidDataException>(() => CreateDiscovery(true).ReadEndpoint(document.RootElement, "authorization_endpoint"));
        }

        [Fact(DisplayName = "HTTPS discovery endpoint may use a separate authority")]
        public void HttpsDiscoveryEndpointMayUseSeparateAuthority()
        {
            using var document = OidcEndpointJson.Create("https://auth.other.test/authorize");

            var exception = Record.Exception(() => CreateDiscovery(true).ReadEndpoint(document.RootElement, "authorization_endpoint"));

            Assert.Null(exception);
        }
    }
}
