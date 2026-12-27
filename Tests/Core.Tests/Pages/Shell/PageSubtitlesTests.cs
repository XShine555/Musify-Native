using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class PageSubtitlesTests
    {
        [Fact]
        public void PlaylistUsesThePlaylistSubtitle()
        {
            var collection = CreateCollection(TestData.Playlist(1, "Mine"), album: null, mix: null);

            Assert.Equal(UiText.CollectionSubtitle, PageSubtitles.ForCollection(collection));
        }

        [Fact]
        public void AlbumUsesTheAlbumsSubtitle()
        {
            var collection = CreateCollection(playlist: null, TestData.Album(1, "owner"), mix: null);

            Assert.Equal(UiText.AlbumsSubtitle, PageSubtitles.ForCollection(collection));
        }

        [Fact]
        public void MixUsesTheMixSubtitle()
        {
            var mix = new Mix(
                Guid.Parse("40000000-0000-0000-0000-000000000001"),
                MixKind.Daily,
                "Daily",
                Subtitle: null,
                ItemCount: 0,
                Items: []);
            var collection = CreateCollection(playlist: null, album: null, mix);

            Assert.Equal(UiText.MixSubtitle, PageSubtitles.ForCollection(collection));
        }

        [Theory]
        [InlineData(" Ada ", "All songs published by Ada.")]
        [InlineData("   ", "Songs published by this user.")]
        public void CreatedSongsNameTheirCreator(string creatorName, string expected)
        {
            Assert.Equal(expected, PageSubtitles.ForCreatedSongs(creatorName));
        }

        [Fact]
        public void RoutesWithoutTheirOwnSubtitleUseTheHomeOne()
        {
            Assert.Equal(UiText.YourSoundtrackStartsHere, PageSubtitles.ForRoute(NativeRoute.Queue));
            Assert.Equal(UiText.MusicSubtitle, PageSubtitles.ForRoute(NativeRoute.Music));
        }

        static CollectionViewModel CreateCollection(Playlist? playlist, Album? album, Mix? mix) =>
            new CollectionViewModel(
                "Collection",
                null,
                null,
                new InertViewModelActions(),
                playlist,
                album,
                mix,
                cover: null,
                artistName: null);
    }
}
