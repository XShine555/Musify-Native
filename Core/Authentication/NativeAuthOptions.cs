namespace Musify.Native.Core.Authentication
{
    public sealed class NativeAuthOptions
    {
        public const string SectionName = "Auth";

        public required Uri Issuer { get; set; }

        public required string ClientId { get; set; }

        public required Uri RedirectUri { get; set; }

        public string Scope { get; set; } = "openid profile email offline_access";

        public bool AllowInsecureHttp { get; set; }

        public void EnsureIssuerTrailingSlash()
        {
            if (Issuer == null || !Issuer.IsAbsoluteUri)
                return;

            Issuer = new Uri(Issuer.AbsoluteUri.TrimEnd('/') + "/");
        }
    }
}
