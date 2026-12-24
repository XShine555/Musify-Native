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

        [Theory]
        [InlineData(AppearanceLayout.Platform, true)]
        [InlineData(AppearanceLayout.Responsive, true)]
        [InlineData(AppearanceLayout.Unknown, false)]
        public void OnlyKnownLayoutsAreAccepted(AppearanceLayout layout, bool isValid)
        {
            var result = new AppearanceOptionsValidator().Validate(
                name: null,
                new AppearanceOptions { Layout = layout });

            Assert.Equal(isValid, result.Succeeded);
        }

        [Fact]
        public void TheDefaultLayoutIsTheOneOfThePlatform()
        {
            Assert.Equal(AppearanceLayout.Platform, new AppearanceOptions().Layout);
        }

        [Fact]
        public void TheDefaultThemeIsDark()
        {
            Assert.Equal(AppearanceTheme.Dark, new AppearanceOptions().Theme);
        }
    }
}
