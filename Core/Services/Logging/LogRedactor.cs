using System.Text.RegularExpressions;

namespace Musify.Native.Core.Services.Logging
{
    public static partial class LogRedactor
    {
        const string Redacted = "<redacted>";

        public static string Redact(string text) =>
            BearerToken().Replace(QueryString().Replace(text, "$1?" + Redacted), "$1 " + Redacted);

        [GeneratedRegex("""([a-z][a-z0-9+.-]*://[^\s?"'<>]*)\?[^\s"'<>]*""", RegexOptions.IgnoreCase)]
        private static partial Regex QueryString();

        [GeneratedRegex("""\b(Bearer)\s+[A-Za-z0-9._~+/=-]+""", RegexOptions.IgnoreCase)]
        private static partial Regex BearerToken();
    }
}
