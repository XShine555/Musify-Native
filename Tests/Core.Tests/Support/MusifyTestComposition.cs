using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Admin;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Pages.Albums;
using Musify.Native.Core.Pages.Collections;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Pages.Favorites;
using Musify.Native.Core.Pages.Home;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Pages.Music;
using Musify.Native.Core.Pages.Notifications;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.Pages.Queue;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.PlayBack.Audio;
using Musify.Native.Core.PlayBack.Devices;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.PlayBack.Remote;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Caching;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class MusifyTestComposition : IAsyncDisposable
    {
        readonly ServiceProvider _provider;

        public MusifyTestComposition(IMusifyApi api, IMediaPlayBack playBack, IAuthenticationSession authentication,
            IRemoteQueue remoteQueue, IUiDispatcher dispatcher, INavigationService navigation)
        {
            Time = TestClock.Create();

            var services = new ServiceCollection();
            services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
            services.AddSingleton<TimeProvider>(Time);
            services.AddSingleton(api);
            services.AddSingleton(playBack);
            services.AddSingleton(authentication);
            services.AddSingleton(remoteQueue);
            services.AddSingleton(dispatcher);
            services.AddSingleton(navigation);
            services.AddSingleton<BackgroundWork>();
            services.AddSingleton<SessionState>();
            services.AddSingleton<LibraryStore>();
            services.AddSingleton<TrackLibraryService>();
            services.AddSingleton<PlaylistLibraryService>();
            services.AddSingleton<AlbumLibraryService>();
            services.AddSingleton<TrackRowRegistry>();
            services.AddSingleton<ArtistNameDirectory>();
            services.AddSingleton<IArtistNames>(provider => provider.GetRequiredService<ArtistNameDirectory>());
            services.AddSingleton<ShellViewModel>();
            services.AddSingleton<ErrorNoticeViewModel>();
            services.AddSingleton<IErrorReporter>(provider => provider.GetRequiredService<ShellViewModel>());
            services.AddSingleton<ILoadingScope>(provider => provider.GetRequiredService<ShellViewModel>());
            services.AddSingleton<TrackLikes>();
            services.AddSingleton<ITrackLikes>(provider => provider.GetRequiredService<TrackLikes>());
            services.AddSingleton<IAudioPreferencesStore, MemoryAudioPreferencesStore>();
            services.AddSingleton<PlayBackSources>();
            services.AddSingleton<IPlayBackSourceProvider>(provider => provider.GetRequiredService<PlayBackSources>());
            services.AddSingleton<IQueueTrackFactory, QueueTrackFactory>();
            services.AddSingleton<NowPlaying>();
            services.AddSingleton<PlayBackQueue>();
            services.AddSingleton(
                provider => new PlayBackDeviceDirectory(provider.GetRequiredService<IRemoteQueue>().DeviceId));
            services.AddSingleton<TrackPlayer>();
            services.AddSingleton<AnonymousPlayBack>();
            services.AddSingleton<RemotePlayBack>();
            services.AddSingleton<RemoteQueueEditor>();
            services.AddSingleton<RemotePlayBackDevices>();
            services.AddSingleton<PlayBackCoordinator>();
            services.AddSingleton<ILibraryPlayBack>(provider => provider.GetRequiredService<PlayBackCoordinator>());
            services.AddSingleton<VolumeControl>();
            services.AddSingleton<PlayerViewModel>();
            services.AddSingleton<QueueViewModel>();
            services.AddSingleton<ITrackActions, TrackRowActions>();
            services.AddSingleton<TrackRowFactory>();
            services.AddSingleton<ITrackViewModelFactory>(provider => provider.GetRequiredService<TrackRowFactory>());
            services.AddSingleton<CollectionTracksLoader>();
            services.AddSingleton<CollectionBrowser>();
            services.AddSingleton<ICollectionActions>(provider => provider.GetRequiredService<CollectionBrowser>());
            services.AddSingleton<CollectionRowFactory>();
            services.AddSingleton<ICollectionViewModelFactory>(
                provider => provider.GetRequiredService<CollectionRowFactory>());
            services.AddSingleton<LibraryCatalog>();
            services.AddSingleton<PlaylistAccess>();
            services.AddSingleton<GenreCatalog>();
            services.AddSingleton<LibraryEdits>();
            services.AddSingleton<EditorNavigation>();
            services.AddTransient<CoAuthorEditorViewModel>();
            services.AddSingleton<PlaylistEditorViewModel>();
            services.AddSingleton<AlbumEditorViewModel>();
            services.AddSingleton<TrackEditorViewModel>();
            services.AddTransient<UploadViewModel>();
            services.AddSingleton<Func<UploadViewModel>>(
                provider => () => provider.GetRequiredService<UploadViewModel>());
            services.AddSingleton<SearchDebouncerFactory>();
            services.AddSingleton<LibraryViewModel>();
            services.AddTransient<CollectionDetailViewModel>();
            services.AddSingleton<Func<CollectionDetailViewModel>>(
                provider => () => provider.GetRequiredService<CollectionDetailViewModel>());
            services.AddSingleton<NowPlayingViewModel>();
            services.AddSingleton<MusicMenuViewModel>();
            services.AddSingleton<IAdminCatalogActions, AdminCatalogActions>();
            services.AddSingleton<SearchViewModel>();
            services.AddSingleton<IFollowStateSink>(provider => provider.GetRequiredService<SearchViewModel>());
            services.AddSingleton<SearchResultsViewModel>();
            services.AddSingleton<HomeViewModel>();
            services.AddSingleton<ViewedProfileViewModel>();
            services.AddSingleton<NotificationsViewModel>();
            services.AddSingleton<FavoritesViewModel>();
            services.AddSingleton<MusicLibraryViewModel>();
            services.AddSingleton<AlbumsViewModel>();
            services.AddSingleton<AdminViewModel>();
            services.AddSingleton<SessionCoordinator>();
            services.AddSingleton<AccountViewModel>();
            services.AddSingleton<ApiConnectivity>();
            services.AddSingleton<ConnectivityViewModel>();
            services.AddSingleton<MusifyViewModel>();
            services.AddSingleton<ShellLayoutViewModel>();
            services.AddSingleton<PageViewModelFactory>();
            services.AddSingleton<BackNavigationRestorer>();

            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
            ViewModel = new TestViewModels(_provider);
            _provider.GetRequiredService<MusifyViewModel>();
            _provider.GetRequiredService<BackNavigationRestorer>();
            PageViewModels = _provider.GetRequiredService<PageViewModelFactory>();
        }

        public FakeTimeProvider Time { get; }

        public TestViewModels ViewModel { get; }

        public PageViewModelFactory PageViewModels { get; }

        public ValueTask DisposeAsync() => _provider.DisposeAsync();
    }
}
