using System.Security.Cryptography;
using System.Text;

namespace Native.Core.Tests.Authentication
{
    internal static class OAuthTextParser
    {
        public static Dictionary<string, string> ParseQuery(string query) => ParsePairs(query.TrimStart('?'));

        public static Dictionary<string, string> ParseForm(string form) => ParsePairs(form.Replace('+', ' '));

        public static string Base64UrlEncode(byte[] value) =>
            Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        public static string S256Challenge(string verifier) =>
            Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

        private static Dictionary<string, string> ParsePairs(string text) =>
            text.Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Select(pair => pair.Split('=', 2))
                .ToDictionary(
                    parts => Uri.UnescapeDataString(parts[0]),
                    parts => Uri.UnescapeDataString(parts[1]),
                    StringComparer.Ordinal);
    }
}
