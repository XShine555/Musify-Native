using Musify.Native.Core.Services.Appearance;

namespace Musify.Native.Core.Tests.Services.Appearance
{
    public sealed class AppearanceOptionsValidatorTests
    {
        [Theory]
        [InlineData(AppearanceTheme.Dark, true)]
        [InlineData(AppearanceTheme.Light, true)]
        [InlineData(AppearanceTheme.Unknown, false)]
        public void OnlyDarkAndLightAreAccepted(AppearanceTheme theme, bool isValid)
        {
            var result = new AppearanceOptionsValidator().Validate(
                name: null,
                new AppearanceOptions { Theme = theme });

            Assert.Equal(isValid, result.Succeeded);
        }

        [Fact]
        public void TheDefaultThemeIsDark()
        {
            Assert.Equal(AppearanceTheme.Dark, new AppearanceOptions().Theme);
        }
    }
}
