using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Authentication;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Admin;
using Musify.Native.Core.Pages.Albums;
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
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.PlayBack.MediaSession;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Appearance;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;
using Musify.Native.PlayBack;
using Musify.Native.Services;
using Musify.Native.Services.Artwork;
using Musify.Native.Shell.Services;

namespace Musify.Native.App
{
    public sealed class AppComposition : IAsyncDisposable
    {
        static readonly TimeSpan _httpConnectionLifetime = TimeSpan.FromMinutes(2);

        readonly ServiceProvider _services;

        readonly ILogger<AppComposition> _logger;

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

        public static StartupResult TryCreate(IConfiguration configuration, IAuthenticationRedirectFlow redirectFlow)
        {
            var services = new ServiceCollection();
            AddAppLogging(services);
            AddShellServices(services);
            var isSignInConfigured = HasSignInSettings(configuration);
            AddConnectedServices(services, configuration, redirectFlow, isSignInConfigured);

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

            return new StartupResult.Started(composition, container.GetRequiredService<AppearanceOptions>().Theme);
        }

        // Builds the composition from services that already hold everything the view models need. TryCreate registers
        // the production services; a caller that replaces the platform services, such as the visual tests, registers
        // AddShellServices, its own platform services and AddViewModelServices.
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
            services.AddSingleton<LibraryStore>();
            services.AddSingleton<TrackLibraryService>();
            services.AddSingleton<PlaylistLibraryService>();
            services.AddSingleton<AlbumLibraryService>();
            services.AddSingleton<ArtworkDownloader>();
            services.AddSingleton<ArtworkLoader>();
            AddSharedState(services);
            AddPlayBackServices(services);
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
            IAuthenticationRedirectFlow redirectFlow,
            bool isSignInConfigured)
        {
            AddApiOptions(services, configuration);
            AddAppearanceOptions(services, configuration);

            services.AddSingleton(_ => CreateHttpClient());
            services.AddSingleton(_ => new StorageHttpClient(CreateHttpClient()));

            services.AddSingleton(provider => SecureSessionStoreFactory.Create(
                provider.GetRequiredService<ILoggerFactory>()));

            services.AddSingleton(redirectFlow);

            services.AddSingleton<ILayoutPreferences>(provider => FileLayoutPreferences.Create(
                provider.GetRequiredService<ILoggerFactory>()));

            if (isSignInConfigured)
            {
                AddAuthenticationOptions(services, configuration);

                services.AddSingleton<OidcDiscovery>();
                services.AddSingleton<AuthorizationCallback>();
                services.AddSingleton<RefreshTokenStore>();
                services.AddSingleton<TokenEndpointClient>();
                services.AddSingleton<UserInfoClient>();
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

            services.AddSingleton<MusifyApiClient>();
            services.AddSingleton<IMusifyApi>(provider => provider.GetRequiredService<MusifyApiClient>());
            services.AddSingleton(provider => PlayBackDeviceIdentityFactory.Create(
                provider.GetRequiredService<ILoggerFactory>()));
            services.AddSingleton<IPlayBackHubConnection, SignalRPlayBackHubConnection>();
            services.AddSingleton<IPlayBackPresence, PlayBackHubPresence>();
            services.AddSingleton<RemoteQueueClient>();
            services.AddSingleton<IRemoteQueue>(provider => provider.GetRequiredService<RemoteQueueClient>());
            services.AddSingleton(provider => PlayBackFactory.Create(
                provider.GetRequiredService<ILoggerFactory>(),
                provider.GetRequiredService<TimeProvider>()));

            AddViewModelServices(services);
        }

        // Options are bound at concrete call sites so the configuration binding generator can emit AOT-safe code.
        // Consumers inject the options class, not IOptions<T>, so each value is also exposed as a singleton.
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

        static HttpClient CreateHttpClient()
        {
            // Each consumer keeps one long-lived client. Recycling pooled connections keeps it aware of DNS changes.
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = _httpConnectionLifetime
            };

            return new HttpClient(handler);
        }

        static void AddSharedState(IServiceCollection services)
        {
            services.AddSingleton<TrackRowRegistry>();
            services.AddSingleton<ArtistNameDirectory>();
            services.AddSingleton<IArtistNames>(provider => provider.GetRequiredService<ArtistNameDirectory>());
            services.AddSingleton<ShellViewModel>();
            services.AddSingleton<IErrorReporter>(provider => provider.GetRequiredService<ShellViewModel>());
            services.AddSingleton<ILoadingScope>(provider => provider.GetRequiredService<ShellViewModel>());
            services.AddSingleton<TrackLikes>();
            services.AddSingleton<ITrackLikes>(provider => provider.GetRequiredService<TrackLikes>());
        }

        static void AddPlayBackServices(IServiceCollection services)
        {
            services.AddSingleton<IRandomSource, SystemRandomSource>();
            services.AddSingleton<PlayBackSources>();
            services.AddSingleton<IPlayBackSourceProvider>(provider => provider.GetRequiredService<PlayBackSources>());
            services.AddSingleton<IQueueTrackFactory, QueueTrackFactory>();
            services.AddSingleton<PlayBackCoordinator>();
            services.AddSingleton(provider => MediaSessionPresenterFactory.Create(
                provider.GetRequiredService<ILoggerFactory>(),
                provider.GetRequiredService<ArtworkDownloader>(),
                provider.GetRequiredService<BackgroundWork>()));
            services.AddSingleton<MediaSessionController>();
            services.AddSingleton<ILibraryPlayBack>(provider => provider.GetRequiredService<PlayBackCoordinator>());
            services.AddSingleton<PlayerViewModel>();
            services.AddSingleton<QueueViewModel>();
        }

        static void AddPageViewModels(IServiceCollection services)
        {
            services.AddSingleton<LibraryViewModel>();
            services.AddSingleton<ITrackViewModelFactory>(provider => provider.GetRequiredService<LibraryViewModel>());
            services.AddSingleton<ICollectionViewModelFactory>(
                provider => provider.GetRequiredService<LibraryViewModel>());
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
#if DEBUG
                builder.AddFilter(typeof(TracingMediaPlayBack).FullName, LogLevel.Debug);
                builder.AddConsole();
#endif
            });

        // Sign-in is optional: it is on when the Auth section holds at least one value. A partial section is then
        // reported by its validator instead of being silently ignored.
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

        // There is no host to validate options on start, so resolve them once here to surface a bad configuration.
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
                // The container only disposes singletons it has created, and it creates them on first use. Resolving
                // the shared client here guarantees it is disposed even when no service uses it.
                container.GetRequiredService<HttpClient>();

                // Nothing else depends on the media controls, so create them here to start listening to playback.
                container.GetRequiredService<MediaSessionController>();

                var composition = new AppComposition(
                    container,
                    container.GetRequiredService<MusifyViewModel>(),
                    container.GetRequiredService<IPageViewModels>(),
                    container.GetRequiredService<INavigationService>(),
                    container.GetRequiredService<IUiDispatcher>(),
                    container.GetRequiredService<IShellServicesFactory>(),
                    container.GetRequiredService<ILayoutPreferences>(),
                    container.GetRequiredService<ArtworkLoader>(),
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
