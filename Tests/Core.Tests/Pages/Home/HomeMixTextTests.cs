using System.Net;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Home
{
    public sealed class HomeMixTextTests
    {
        [Theory]
        [InlineData("\"kind\":\"Discovery\",", UiText.DiscoveryMixTitle, UiText.DiscoveryMixSubtitle)]
        [InlineData("\"kind\":\"Daily\",", UiText.DailyMixTitle, UiText.DailyMixSubtitle)]
        [InlineData("\"kind\":\"Seasonal\",", "Server title", "Server subtitle")]
        [InlineData("", "Server title", "Server subtitle")]
        public async Task AMixShowsTheTextOfItsKindAndFallsBackToTheServerText(
            string kindJson,
            string expectedTitle,
            string expectedSubtitle)
        {
            var server = new LibraryServer
            {
                Intercept = request => request.RequestUri?.AbsolutePath == "/api/mixes"
                    ? TestResponses.JsonText(CreateMixesJson(kindJson), HttpStatusCode.OK)
                    : null
            };
            await using var host = new ViewModelHost(server, signedIn: true);
            await host.InitializeAsync();

            await host.ViewModel.Home.LoadAsync(TestContext.Current.CancellationToken);

            var mix = Assert.Single(host.ViewModel.Home.Mixes);
            Assert.Equal(expectedTitle, mix.Title);
            Assert.Equal(expectedSubtitle, mix.Subtitle);
        }

        static string CreateMixesJson(string kindJson) =>
            $$"""
            [{"id":"40000000-0000-0000-0000-000000000001",{{kindJson}}"title":"Server title","subtitle":"Server subtitle","itemCount":0,"items":[]}]
            """;
    }
}
