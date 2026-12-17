using Microsoft.Extensions.Options;
using Musify.Native.Core.Api.Http;

namespace Musify.Native.Core.Tests.Api
{
    public sealed class MusifyApiOptionsTests
    {
        [Theory]
        [InlineData("https://musify.test/api")]
        [InlineData("https://musify.test/api/")]
        [InlineData("http://127.0.0.1:5111")]
        public void BaseAddressAlwaysEndsWithSlash(string configuredAddress)
        {
            var options = new MusifyApiOptions { BaseAddress = new Uri(configuredAddress) };

            options.EnsureTrailingSlash();

            Assert.EndsWith("/", options.BaseAddress.AbsoluteUri, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("https://musify.test/api")]
        [InlineData("http://127.0.0.1:5111/")]
        public void ValidAddressSucceeds(string configuredAddress)
        {
            var result = Validate(new Uri(configuredAddress));

            Assert.True(result.Succeeded);
        }

        [Fact]
        public void MissingAddressFailsAndNamesTheSetting()
        {
            var options = new MusifyApiOptions { BaseAddress = null! };

            var result = new MusifyApiOptionsValidator().Validate(name: null, options);

            Assert.True(result.Failed);
            Assert.Contains("Api:BaseAddress", result.FailureMessage, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("musify.test/api")]
        [InlineData("ftp://musify.test/api")]
        [InlineData("https://user:secret@musify.test/api")]
        public void InvalidAddressFailsWithoutEchoingTheValue(string configuredAddress)
        {
            var result = Validate(new Uri(configuredAddress, UriKind.RelativeOrAbsolute));

            Assert.True(result.Failed);
            Assert.DoesNotContain("secret", result.FailureMessage, StringComparison.Ordinal);
            Assert.DoesNotContain("musify.test", result.FailureMessage, StringComparison.Ordinal);
        }

        static ValidateOptionsResult Validate(Uri address) =>
            new MusifyApiOptionsValidator().Validate(name: null, new MusifyApiOptions { BaseAddress = address });
    }
}
