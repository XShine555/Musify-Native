using System.Security.Cryptography;
using System.Text;
using Native.Core.Services.Authentication;

namespace Native.Core.Auth
{
    /// <summary>One authorization request: the anti-forgery state and the PKCE verifier and challenge (RFC 7636, S256).</summary>
    internal sealed record PkceRequest(string State, string CodeVerifier, string CodeChallenge)
    {
        public static PkceRequest Create()
        {
            var state = CreateRandomValue();
            var verifier = CreateRandomValue();
            var challenge = Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

            return new PkceRequest(state, verifier, challenge);
        }

        public Uri BuildAuthorizationUri(Uri endpoint, NativeAuthOptions options)
        {
            var query = new Dictionary<string, string>
            {
                ["client_id"] = options.ClientId,
                ["redirect_uri"] = options.RedirectUri.AbsoluteUri,
                ["response_type"] = "code",
                ["scope"] = options.Scope,
                ["state"] = State,
                ["code_challenge"] = CodeChallenge,
                ["code_challenge_method"] = "S256"
            };

            var separator = string.IsNullOrEmpty(endpoint.Query) ? "?" : "&";
            return new Uri(endpoint.AbsoluteUri + separator + string.Join("&", query.Select(pair =>
                $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}")));
        }

        private static string CreateRandomValue() => Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        private static string Base64UrlEncode(byte[] value) =>
            Convert.ToBase64String(value)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
    }
}
