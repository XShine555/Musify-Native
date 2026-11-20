namespace Musify.Native.Core.Services.Authentication
{
    public sealed class NativeAuthOptions
    {
        public const string SectionName = "Auth";

        public required Uri Issuer { get; set; }

        public required string ClientId { get; set; }

        public required Uri RedirectUri { get; set; }

        public string Scope { get; set; } = "openid profile email offline_access";

        public bool AllowInsecureHttp { get; set; }

        // Discovery paths resolve under the issuer only when its address ends with a slash.
        // Runs before validation, which reports an unset or relative issuer.
        public void EnsureIssuerTrailingSlash()
        {
            if (Issuer == null || !Issuer.IsAbsoluteUri)
                return;

            Issuer = new Uri(Issuer.AbsoluteUri.TrimEnd('/') + "/");
        }
    }
}
