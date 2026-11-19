using Musify.Native.Core.Auth;
using Musify.Native.Core.Services.Authentication;
using Musify.Native.Core.Services.Configuration;

namespace Musify.Native.Core.Tests.Authentication
{
    public sealed class AuthConfigTests
    {
        const string DockerIssuer = "http://host.docker.internal:8088/realms/musify/";

        const string LoopbackRedirect = "http://127.0.0.1:56618/callback";

        [Fact(DisplayName = "Core reads the embedded settings fallback")]
        public void CoreReadsEmbeddedSettingsFallback()
        {
            using var _ = AuthConfigEnvironment.Capture();

            Assert.Equal(
                "openid profile email offline_access",
                NativeConfiguration.GetValue("MUSIFY_OIDC_SCOPE", "oidcScope"));
        }

        [Fact(DisplayName = "Environment configuration overrides the embedded fallback")]
        public void EnvironmentConfigurationOverridesEmbeddedFallback()
        {
            using var _ = AuthConfigEnvironment.Capture();
            AuthConfigEnvironment.Set("MUSIFY_OIDC_SCOPE", "  openid custom  ");

            Assert.Equal("openid custom", NativeConfiguration.GetValue("MUSIFY_OIDC_SCOPE", "oidcScope"));
        }

        [Fact(DisplayName = "Missing OIDC configuration stays unconfigured")]
        public void MissingConfigurationStaysUnconfigured()
        {
            using var _ = AuthConfigEnvironment.Capture();

            Assert.Null(NativeAuthOptions.FromEnvironment());
        }

        [Fact(DisplayName = "Non-loopback HTTP issuer is rejected by default")]
        public void NonLoopbackHttpIssuerIsRejectedByDefault()
        {
            using var _ = AuthConfigEnvironment.Capture();
            AuthConfigEnvironment.Configure("http://host.docker.internal:8088/realms/musify", LoopbackRedirect, null);

            Assert.Throws<InvalidOperationException>(() => NativeAuthOptions.FromEnvironment());
        }

        [Fact(DisplayName = "Explicit opt-in accepts the HTTP Docker alias issuer")]
        public void ExplicitOptInAcceptsHttpDockerAliasIssuer()
        {
            using var _ = AuthConfigEnvironment.Capture();
            AuthConfigEnvironment.Configure("http://host.docker.internal:8088/realms/musify", LoopbackRedirect, "true");

            var optedIn = NativeAuthOptions.FromEnvironment()!;

            Assert.True(optedIn.AllowInsecureHttp && optedIn.Issuer.Scheme == Uri.UriSchemeHttp);
        }

        [Fact(DisplayName = "Loopback HTTP issuer remains available without opt-in")]
        public void LoopbackHttpIssuerRemainsAvailableWithoutOptIn()
        {
            using var _ = AuthConfigEnvironment.Capture();
            AuthConfigEnvironment.Configure("http://127.0.0.1:8088/realms/musify", LoopbackRedirect, null);

            var options = NativeAuthOptions.FromEnvironment();

            Assert.NotNull(options);
            Assert.False(options.AllowInsecureHttp);
        }

        [Fact(DisplayName = "Opt-in does not permit unsupported issuer schemes")]
        public void OptInDoesNotPermitUnsupportedIssuerSchemes()
        {
            using var _ = AuthConfigEnvironment.Capture();
            AuthConfigEnvironment.Configure("ftp://host.docker.internal:8088/realms/musify", LoopbackRedirect, "true");

            Assert.Throws<InvalidOperationException>(() => NativeAuthOptions.FromEnvironment());
        }

        [Fact(DisplayName = "Issuer credentials remain forbidden")]
        public void IssuerCredentialsRemainForbidden()
        {
            using var _ = AuthConfigEnvironment.Capture();
            AuthConfigEnvironment.Configure(
                "http://user:secret@host.docker.internal:8088/realms/musify",
                LoopbackRedirect,
                "true");

            Assert.Throws<InvalidOperationException>(() => NativeAuthOptions.FromEnvironment());
        }

        [Fact(DisplayName = "Redirect credentials remain forbidden")]
        public void RedirectCredentialsRemainForbidden()
        {
            using var _ = AuthConfigEnvironment.Capture();
            AuthConfigEnvironment.Configure(
                "http://host.docker.internal:8088/realms/musify",
                "http://user:secret@127.0.0.1:56618/callback",
                "true");

            Assert.Throws<InvalidOperationException>(() => NativeAuthOptions.FromEnvironment());
        }

        [Fact(DisplayName = "HTTP opt-in does not weaken redirect validation")]
        public void HttpOptInDoesNotWeakenRedirectValidation()
        {
            using var _ = AuthConfigEnvironment.Capture();
            AuthConfigEnvironment.Configure(
                "http://host.docker.internal:8088/realms/musify",
                "http://192.168.1.9:56618/callback",
                "true");

            Assert.Throws<InvalidOperationException>(() => NativeAuthOptions.FromEnvironment());
        }

        [Fact(DisplayName = "Malformed HTTP opt-in configuration is rejected")]
        public void MalformedHttpOptInIsRejected()
        {
            using var _ = AuthConfigEnvironment.Capture();
            AuthConfigEnvironment.Configure("http://host.docker.internal:8088/realms/musify", LoopbackRedirect, "yes");

            Assert.Throws<InvalidOperationException>(() => NativeAuthOptions.FromEnvironment());
        }

        [Fact(DisplayName = "Opted-in HTTP discovery endpoint on the configured authority is accepted")]
        public void OptedInDiscoveryEndpointOnConfiguredAuthorityIsAccepted()
        {
            using var document = OidcEndpointJson.Create("http://host.docker.internal:8088/authorize");

            var exception = Record.Exception(() => OidcDiscovery.ReadEndpoint(document.RootElement,
                "authorization_endpoint", new Uri(DockerIssuer), true));

            Assert.Null(exception);
        }

        [Fact(DisplayName = "Opted-in HTTP discovery endpoint on a different authority is rejected")]
        public void OptedInDiscoveryEndpointOnDifferentAuthorityIsRejected()
        {
            using var document = OidcEndpointJson.Create("http://auth.other.test:8088/authorize");

            Assert.Throws<InvalidDataException>(() => OidcDiscovery.ReadEndpoint(document.RootElement,
                "authorization_endpoint", new Uri(DockerIssuer), true));
        }

        [Fact(DisplayName = "Opt-in does not allow a mismatched loopback discovery authority")]
        public void OptInDoesNotAllowMismatchedLoopbackDiscoveryAuthority()
        {
            using var document = OidcEndpointJson.Create("http://127.0.0.1:8088/authorize");

            Assert.Throws<InvalidDataException>(() => OidcDiscovery.ReadEndpoint(document.RootElement,
                "authorization_endpoint", new Uri(DockerIssuer), true));
        }

        [Fact(DisplayName = "Non-loopback HTTP discovery endpoint is rejected without opt-in")]
        public void NonLoopbackHttpDiscoveryEndpointIsRejectedWithoutOptIn()
        {
            using var document = OidcEndpointJson.Create("http://auth.other.test:8088/authorize");

            Assert.Throws<InvalidDataException>(() => OidcDiscovery.ReadEndpoint(document.RootElement,
                "authorization_endpoint", new Uri(DockerIssuer), false));
        }

        [Fact(DisplayName = "Loopback HTTP discovery endpoint retains existing allowance")]
        public void LoopbackHttpDiscoveryEndpointRetainsExistingAllowance()
        {
            using var document = OidcEndpointJson.Create("http://127.0.0.1:8088/authorize");

            var exception = Record.Exception(() => OidcDiscovery.ReadEndpoint(document.RootElement,
                "authorization_endpoint", new Uri(DockerIssuer), false));

            Assert.Null(exception);
        }

        [Fact(DisplayName = "Discovery endpoint credentials are rejected")]
        public void DiscoveryEndpointCredentialsAreRejected()
        {
            using var document = OidcEndpointJson.Create("http://user:secret@host.docker.internal:8088/authorize");

            Assert.Throws<InvalidDataException>(() => OidcDiscovery.ReadEndpoint(document.RootElement,
                "authorization_endpoint", new Uri(DockerIssuer), true));
        }

        [Fact(DisplayName = "Unsupported discovery endpoint schemes are rejected")]
        public void UnsupportedDiscoveryEndpointSchemesAreRejected()
        {
            using var document = OidcEndpointJson.Create("ftp://host.docker.internal:8088/authorize");

            Assert.Throws<InvalidDataException>(() => OidcDiscovery.ReadEndpoint(document.RootElement,
                "authorization_endpoint", new Uri(DockerIssuer), true));
        }

        [Fact(DisplayName = "HTTPS discovery endpoint may use a separate authority")]
        public void HttpsDiscoveryEndpointMayUseSeparateAuthority()
        {
            using var document = OidcEndpointJson.Create("https://auth.other.test/authorize");

            var exception = Record.Exception(() => OidcDiscovery.ReadEndpoint(document.RootElement,
                "authorization_endpoint", new Uri(DockerIssuer), true));

            Assert.Null(exception);
        }
    }
}
