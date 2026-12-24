using Musify.Native.Core.Services.Logging;

namespace Musify.Native.Core.Tests.Services.Logging
{
    public sealed class LogRedactorTests
    {
        [Theory]
        [InlineData(
            "Could not open https://musify.test/stream/a.m3u8?t=secret-ticket&b=1 now",
            "Could not open https://musify.test/stream/a.m3u8?<redacted> now")]
        [InlineData(
            "Callback com.musify.app://oauth/callback?code=abc&state=def",
            "Callback com.musify.app://oauth/callback?<redacted>")]
        [InlineData("Authorization: Bearer abc.def-ghi", "Authorization: Bearer <redacted>")]
        [InlineData("The queue has 3 tracks?", "The queue has 3 tracks?")]
        public void SecretsInAddressesAndHeadersAreRemoved(string text, string expected)
        {
            Assert.Equal(expected, LogRedactor.Redact(text));
        }
    }
}
