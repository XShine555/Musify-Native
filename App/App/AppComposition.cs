using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Endpoints;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Authentication;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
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
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.PlayBack.Audio;
using Musify.Native.Core.PlayBack.Devices;
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.PlayBack.MediaSession;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.PlayBack.Remote;
using Musify.Native.Core.Services.Appearance;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Caching;
using Musify.Native.Core.Services.Logging;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;
using Musify.Native.PlayBack;
using Musify.Native.Services;
using Musify.Native.Services.Artwork;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shell.Services;

namespace Musify.Native.App
{
    public sealed class AppComposition : IAsyncDisposable
    {
        static readonly TimeSpan _httpConnectionLifetime = TimeSpan.FromMinutes(2);

        static readonly TimeSpan _apiRequestTimeout = TimeSpan.FromSeconds(30);

        const long ApiCacheMaximumBytes = 64L * 1024 * 1024;

        const long ArtworkCacheMaximumBytes = 256L * 1024 * 1024;

        const long LogMaximumBytes = 1024 * 1024;

        readonly ServiceProvider _services;

        readonly BackgroundWork _background;

        readonly ILogger<AppComposition> _logger;

        bool _isStarted;

        int _disposeStarted;

        AppComposition(
            ServiceProvider services,
            MusifyViewModel viewModel,
            IPageViewModels pageViewModels,
            INavigationService navigationService,
            IUiDispatcher uiDispatcher,
            IShellServicesFactory shellServicesFactory,
            ILayoutPreferences layoutPreferences,
            ArtworkLoader artworkLoader,
            ViewportLimits viewportLimits,
            BackgroundWork background,
            ILogger<AppComposition> logger)
        {
            _services = services;
            ViewModel = viewModel;
            PageViewModels = pageViewModels;
            NavigationService = navigationService;
            UiDispatcher = uiDispatcher;
            ShellServicesFactory = shellServicesFactory;
            LayoutPreferences = layoutPreferences;
            ArtworkLoader = artworkLoader;
            ViewportLimits = viewportLimits;
            _background = background;
            _logger = logger;
        }

        public MusifyViewModel ViewModel { get; }

        public IPageViewModels PageViewModels { get; }

        public INavigationService NavigationService { get; }

        public IUiDispatcher UiDispatcher { get; }

        public IShellServicesFactory ShellServicesFactory { get; }

        public ArtworkLoader ArtworkLoader { get; }

        public ILogger Logger => _logger;

        public ILayoutPreferences LayoutPreferences { get; }

        public ViewportLimits ViewportLimits { get; }

        public void Start()
        {
            if (_isStarted)
                return;

            _isStarted = true;
            _background.Run(ViewModel.Session.InitializeAsync, "Native initialization");
            _background.Run(ViewModel.PlayBack.PrepareAudioAsync, "Prepare audio engine");
        }

        public static StartupResult TryCreate(IConfiguration configuration)
        {
            var services = new ServiceCollection();
            AddAppLogging(services);
            AddShellServices(services);
            var isSignInConfigured = HasSignInSettings(configuration);
            AddConnectedServices(services, configuration, isSignInConfigured);

            var container = BuildContainer(services);
            var failure = FindConfigurationFailure(container, isSignInConfigured);
            if (failure != null)
            {
                container.Dispose();
                return new StartupResult.Misconfigured(failure);
            }

            var composition = Compose(container);
            composition._logger.LogInformation(
                "Musify API configured at {ApiAuthority}.",
                container.GetRequiredService<MusifyApiOptions>().BaseAddress.GetLeftPart(UriPartial.Authority));

            return new StartupResult.Started(
                composition,
                container.GetRequiredService<AppearanceOptions>().Theme,
                container.GetRequiredService<IAuthenticationRedirectFlow>(),
                container.GetRequiredService<IMediaSessionPresenter>());
        }

        public static AppComposition Create(IServiceCollection services) => Compose(BuildContainer(services));

        public static void AddShellServices(IServiceCollection services)
        {
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();
            services.AddSingleton<IShellServicesFactory, AvaloniaShellServicesFactory>();
            services.AddSingleton<BackgroundWork>();
        }

        public static void AddViewModelServices(IServiceCollection services)
        {
            services.AddSingleton<SessionState>();
            services.AddSingleton<ApiConnectivity>();
            services.AddSingleton<ConnectivityViewModel>();
            services.AddSingleton<IConnectivityProbe, ApiConnectivityProbe>();
            services.AddSingleton<ISessionRefresh>(provider => provider.GetRequiredService<SessionCoordinator>());
            services.AddSingleton<ReconnectionRefresher>();
            services.AddSingleton<BackNavigationRestorer>();
            services.AddSingleton<LibraryStore>();
            services.AddSingleton<TrackLibraryService>();
            services.AddSingleton<PlaylistLibraryService>();
            services.AddSingleton<AlbumLibraryService>();
            services.AddSingleton<ArtworkLoader>();
            AddSharedState(services);
            AddPlayBackServices(services);
            AddLibraryServices(services);
            AddEditors(services);
            AddPageViewModels(services);
        }

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposeStarted, 1) == 1)
                return ValueTask.CompletedTask;

            return _services.DisposeAsync();
        }

        static void AddConnectedServices(
            IServiceCollection services,
            IConfiguration configuration,
            bool isSignInConfigured)
        {
            AddApiOptions(services, configuration);
            AddAppearanceOptions(services, configuration);

            services.AddSingleton(_ => CreateHttpClient());
            services.AddSingleton(_ => new StorageHttpClient(CreateStorageClient()));

            PlatformServices.AddPlatformServices(services);
            services.AddSingleton(provider =>
                provider.GetRequiredService<AppearanceOptions>().Layout == AppearanceLayout.Responsive
                    ? ViewportLimits.Unlimited
                    : PlatformServices.ViewportLimits);

            services.AddSingleton<ILayoutPreferences>(provider => FileLayoutPreferences.Create(
                provider.GetRequiredService<ILoggerFactory>()));
            services.AddSingleton<IAudioPreferencesStore>(provider => new FileAudioPreferencesStore(
                AppDataPaths.AudioPreferences,
                provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<ILogger<FileAudioPreferencesStore>>()));

            if (isSignInConfigured)
            {
                AddAuthenticationOptions(services, configuration);

                services.AddSingleton<OidcDiscovery>();
                services.AddSingleton<AuthorizationCallback>();
                services.AddSingleton<RefreshTokenStore>();
                services.AddSingleton<TokenEndpointClient>();
                services.AddSingleton<UserInfoClient>();
                services.AddSingleton<ILastUserStore>(provider => new FileLastUserStore(
                    AppDataPaths.LastUser,
                    provider.GetRequiredService<ILogger<FileLastUserStore>>()));
                services.AddSingleton<AuthenticationService>();
                services.AddSingleton<IAuthenticationSession>(provider =>
                    provider.GetRequiredService<AuthenticationService>());
            }
            else
            {
                services.AddSingleton<UnconfiguredAuthentication>();
                services.AddSingleton<IAuthenticationSession>(provider =>
                    provider.GetRequiredService<UnconfiguredAuthentication>());
            }

            services.AddSingleton<IAccessTokenProvider>(provider =>
                provider.GetRequiredService<IAuthenticationSession>());

            services.AddSingleton(provider => new CachedApiHttpClient(CreateCachedApiClient(provider)));
            services.AddSingleton(provider => new ArtworkHttpClient(CreateArtworkClient(provider)));
            services.AddSingleton(provider => new MusifyApiClient(
                provider.GetRequiredService<CachedApiHttpClient>().Client,
                provider.GetRequiredService<StorageHttpClient>(),
                provider.GetRequiredService<MusifyApiOptions>(),
                provider.GetRequiredService<IAccessTokenProvider>(),
                provider.GetRequiredService<ILoggerFactory>()));
            services.AddSingleton<IMusifyApi>(provider => provider.GetRequiredService<MusifyApiClient>());
            services.AddSingleton(provider => PlayBackDeviceIdentityFactory.Create(
                provider.GetRequiredService<PlayBackDeviceDescription>(),
                provider.GetRequiredService<ILoggerFactory>()));
            services.AddSingleton<IPlayBackHubConnection, SignalRPlayBackHubConnection>();
            services.AddSingleton<IPlayBackPresence, PlayBackHubPresence>();
            services.AddSingleton<PlayBackApi>();
            services.AddSingleton<RemoteQueueClient>();
            services.AddSingleton<IRemoteQueue>(provider => provider.GetRequiredService<RemoteQueueClient>());

            AddViewModelServices(services);
            services.AddSingleton(provider => new ArtworkDownloader(
                provider.GetRequiredService<ArtworkHttpClient>().Client,
                provider.GetRequiredService<ILogger<ArtworkDownloader>>()));
        }

        static void AddApiOptions(IServiceCollection services, IConfiguration configuration)
        {
            services
                .AddOptions<MusifyApiOptions>()
                .Bind(configuration.GetSection(MusifyApiOptions.SectionName))
                .PostConfigure(options => options.EnsureTrailingSlash());

            services.AddSingleton<IValidateOptions<MusifyApiOptions>, MusifyApiOptionsValidator>();
            services.AddSingleton(provider => provider.GetRequiredService<IOptions<MusifyApiOptions>>().Value);
        }

        static void AddAppearanceOptions(IServiceCollection services, IConfiguration configuration)
        {
            services
                .AddOptions<AppearanceOptions>()
                .Bind(configuration.GetSection(AppearanceOptions.SectionName));

            services.AddSingleton<IValidateOptions<AppearanceOptions>, AppearanceOptionsValidator>();
            services.AddSingleton(provider => provider.GetRequiredService<IOptions<AppearanceOptions>>().Value);
        }

        static void AddAuthenticationOptions(IServiceCollection services, IConfiguration configuration)
        {
            services
                .AddOptions<NativeAuthOptions>()
                .Bind(configuration.GetSection(NativeAuthOptions.SectionName))
                .PostConfigure(options => options.EnsureIssuerTrailingSlash());

            services.AddSingleton<IValidateOptions<NativeAuthOptions>, NativeAuthOptionsValidator>();
            services.AddSingleton(provider => provider.GetRequiredService<IOptions<NativeAuthOptions>>().Value);
        }

        static HttpClient CreateHttpClient() => new HttpClient(CreateSocketsHandler());

        static HttpClient CreateStorageClient() =>
            new HttpClient(CreateSocketsHandler()) { Timeout = Timeout.InfiniteTimeSpan };

        static SocketsHttpHandler CreateSocketsHandler() => new SocketsHttpHandler
        {
            PooledConnectionLifetime = _httpConnectionLifetime
        };

        static HttpClient CreateCachedApiClient(IServiceProvider provider)
        {
            var handler = new ApiCachingHandler(
                CreateResponseStore(provider, AppDataPaths.ApiCache, ApiCacheMaximumBytes),
                provider.GetRequiredService<SessionState>(),
                provider.GetRequiredService<ApiConnectivity>(),
                provider.GetRequiredService<MusifyApiOptions>().BaseAddress)
            {
                InnerHandler = CreateSocketsHandler()
            };

            return new HttpClient(handler) { Timeout = _apiRequestTimeout };
        }

        static HttpClient CreateArtworkClient(IServiceProvider provider)
        {
            var handler = new ArtworkCachingHandler(
                CreateResponseStore(provider, AppDataPaths.ArtworkCache, ArtworkCacheMaximumBytes))
            {
                InnerHandler = new ArtworkAuthorizationHandler(
                    provider.GetRequiredService<IAccessTokenProvider>(),
                    provider.GetRequiredService<MusifyApiOptions>())
                {
                    InnerHandler = CreateSocketsHandler()
                }
            };

            return new HttpClient(handler);
        }

        static BackgroundResponseStore CreateResponseStore(
            IServiceProvider provider,
            string directory,
            long maximumBytes) =>
            new BackgroundResponseStore(
                new FileResponseStore(
                    directory,
                    maximumBytes,
                    provider.GetRequiredService<TimeProvider>(),
                    provider.GetRequiredService<ILogger<FileResponseStore>>()),
                provider.GetRequiredService<BackgroundWork>());

        static void AddSharedState(IServiceCollection services)
        {
            services.AddSingleton<TrackRowRegistry>();
            services.AddSingleton<ArtistNameDirectory>();
            services.AddSingleton<IArtistNames>(provider => provider.GetRequiredService<ArtistNameDirectory>());
            services.AddSingleton<ShellViewModel>();
            services.AddSingleton<IErrorReporter>(provider => provider.GetRequiredService<ShellViewModel>());
            services.AddSingleton<ILoadingScope>(provider => provider.GetRequiredService<ShellViewModel>());
            services.AddSingleton<ErrorNoticeViewModel>();
            services.AddSingleton<TrackLikes>();
            services.AddSingleton<ITrackLikes>(provider => provider.GetRequiredService<TrackLikes>());
        }

        static void AddPlayBackServices(IServiceCollection services)
        {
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
            services.AddSingleton<MediaSessionController>();
            services.AddSingleton<ILibraryPlayBack>(provider => provider.GetRequiredService<PlayBackCoordinator>());
            services.AddSingleton<VolumeControl>();
            services.AddSingleton<PlayerViewModel>();
            services.AddSingleton<QueueViewModel>();
        }

        static void AddLibraryServices(IServiceCollection services)
        {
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
        }

        static void AddEditors(IServiceCollection services)
        {
            services.AddSingleton<EditorNavigation>();
            services.AddTransient<CoAuthorEditorViewModel>();
            services.AddSingleton<PlaylistEditorViewModel>();
            services.AddSingleton<AlbumEditorViewModel>();
            services.AddSingleton<TrackEditorViewModel>();
            services.AddTransient<UploadViewModel>();
            services.AddSingleton<Func<UploadViewModel>>(
                provider => () => provider.GetRequiredService<UploadViewModel>());
        }

        static void AddPageViewModels(IServiceCollection services)
        {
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
            services.AddSingleton<MusifyViewModel>();
            services.AddSingleton<ShellLayoutViewModel>();
            services.AddSingleton<PageViewModelFactory>();
            services.AddSingleton<IPageViewModels>(provider => provider.GetRequiredService<PageViewModelFactory>());
        }

        static void AddAppLogging(IServiceCollection services) =>
            services.AddLogging(builder =>
            {
                builder.AddDebug();
                builder.Services.AddSingleton<ILoggerProvider>(provider => new FileLoggerProvider(
                    new LogFile(AppDataPaths.Log, LogMaximumBytes),
                    provider.GetRequiredService<TimeProvider>()));
#if DEBUG
                builder.AddFilter(typeof(TracingMediaPlayBack).FullName, LogLevel.Debug);
                builder.AddConsole();
#endif
            });

        static bool HasSignInSettings(IConfiguration configuration) => configuration
            .GetSection(NativeAuthOptions.SectionName)
            .GetChildren()
            .Any(setting => !string.IsNullOrWhiteSpace(setting.Value));

        static ServiceProvider BuildContainer(IServiceCollection services) =>
            services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });

        static string? FindConfigurationFailure(ServiceProvider container, bool isSignInConfigured)
        {
            try
            {
                container.GetRequiredService<MusifyApiOptions>();
                container.GetRequiredService<AppearanceOptions>();
                if (isSignInConfigured)
                    container.GetRequiredService<NativeAuthOptions>();

                return null;
            }
            catch (OptionsValidationException exception)
            {
                return string.Join(" ", exception.Failures);
            }
            catch (InvalidOperationException exception)
            {
                container.GetRequiredService<ILogger<AppComposition>>()
                    .LogWarning(exception, "A configuration value could not be read.");

                return UiText.InvalidConfigurationValue;
            }
        }

        static AppComposition Compose(ServiceProvider container)
        {
            var logger = container.GetRequiredService<ILogger<AppComposition>>();
            var isOwnedByComposition = false;

            try
            {
                container.GetRequiredService<MediaSessionController>();
                container.GetRequiredService<ReconnectionRefresher>();
                container.GetRequiredService<BackNavigationRestorer>();

                var composition = new AppComposition(
                    container,
                    container.GetRequiredService<MusifyViewModel>(),
                    container.GetRequiredService<IPageViewModels>(),
                    container.GetRequiredService<INavigationService>(),
                    container.GetRequiredService<IUiDispatcher>(),
                    container.GetRequiredService<IShellServicesFactory>(),
                    container.GetRequiredService<ILayoutPreferences>(),
                    container.GetRequiredService<ArtworkLoader>(),
                    container.GetRequiredService<ViewportLimits>(),
                    container.GetRequiredService<BackgroundWork>(),
                    logger);
                isOwnedByComposition = true;
                logger.LogInformation("Native composition started.");

                return composition;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Native composition failed to start.");
                throw;
            }
            finally
            {
                if (!isOwnedByComposition)
                    container.Dispose();
            }
        }
    }
}
