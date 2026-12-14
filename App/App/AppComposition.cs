using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Musify.Native.Core.Api;
using Musify.Native.Core.Auth;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Appearance;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Services.Authentication;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Session;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.ViewModels;
using Musify.Native.PlayBack;
using Musify.Native.Services;
using Musify.Native.Shell.Services;

namespace Musify.Native.App
{
    public sealed class AppComposition : IAsyncDisposable
    {
        static readonly TimeSpan _httpConnectionLifetime = TimeSpan.FromMinutes(2);

        readonly ServiceProvider _services;

        readonly ILogger<AppComposition> _logger;

        int _disposeStarted;

        AppComposition(ServiceProvider services, MusifyViewModel viewModel, INavigationService navigationService,
            IUiDispatcher uiDispatcher, IShellServicesFactory shellServicesFactory, ArtworkLoader artworkLoader,
            ILogger<AppComposition> logger)
        {
            _services = services;
            ViewModel = viewModel;
            NavigationService = navigationService;
            UiDispatcher = uiDispatcher;
            ShellServicesFactory = shellServicesFactory;
            ArtworkLoader = artworkLoader;
            _logger = logger;
        }

        public MusifyViewModel ViewModel { get; }

        public INavigationService NavigationService { get; }

        public IUiDispatcher UiDispatcher { get; }

        public IShellServicesFactory ShellServicesFactory { get; }

        public ArtworkLoader ArtworkLoader { get; }

        // Absent in test compositions, which must not read or write the user's files.
        public ILayoutPreferences? LayoutPreferences => _services.GetService<ILayoutPreferences>();

        public static StartUpResult TryCreate(IConfiguration configuration, IAuthenticationRedirectFlow redirectFlow)
        {
            var services = CreateServices();
            var isSignInConfigured = HasSignInSettings(configuration);
            AddConnectedServices(services, configuration, redirectFlow, isSignInConfigured);

            var container = BuildContainer(services);
            var failure = FindConfigurationFailure(container, isSignInConfigured);
            if (failure != null)
            {
                container.Dispose();
                return new StartUpResult.Misconfigured(failure);
            }

            var composition = Compose(container);
            composition._logger.LogInformation(
                "Musify API configured at {ApiAuthority}.",
                container.GetRequiredService<MusifyApiOptions>().BaseAddress.GetLeftPart(UriPartial.Authority));

            return new StartUpResult.Started(composition, container.GetRequiredService<AppearanceOptions>().Theme);
        }

        public static AppComposition CreateForTesting(IMusifyApi api, IMediaPlayback playback,
            IAuthenticationSession authentication, IRemoteQueue remoteQueue, HttpClient ownedHttpClient,
            INavigationService navigationService, IUiDispatcher uiDispatcher)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton(navigationService);
            services.AddSingleton(uiDispatcher);
            services.AddSingleton<IShellServicesFactory, AvaloniaShellServicesFactory>();
            services.AddSingleton<BackgroundWork>();
            services.AddSingleton(container => ownedHttpClient);
            services.AddSingleton(api);
            services.AddSingleton(playback);
            services.AddSingleton(authentication);
            services.AddSingleton(remoteQueue);
            AddViewModelServices(services);

            return Compose(BuildContainer(services));
        }

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposeStarted, 1) == 1)
                return ValueTask.CompletedTask;

            return _services.DisposeAsync();
        }

        static void AddConnectedServices(
            ServiceCollection services,
            IConfiguration configuration,
            IAuthenticationRedirectFlow redirectFlow,
            bool isSignInConfigured)
        {
            AddApiOptions(services, configuration);
            AddAppearanceOptions(services, configuration);

            services.AddSingleton(_ => CreateHttpClient());

            services.AddSingleton(provider => SecureSessionStoreFactory.Create(
                provider.GetRequiredService<ILoggerFactory>()));

            services.AddSingleton(redirectFlow);

            services.AddSingleton<ILayoutPreferences>(provider => FileLayoutPreferences.Create(
                provider.GetRequiredService<ILoggerFactory>()));

            if (isSignInConfigured)
            {
                AddAuthenticationOptions(services, configuration);

                services.AddSingleton<OidcDiscovery>();
                services.AddSingleton<AuthorizationCallBack>();
                services.AddSingleton<RefreshTokenStore>();
                services.AddSingleton<TokenEndpointClient>();
                services.AddSingleton<UserInfoClient>();
                services.AddSingleton<AuthenticationService>();
                services.AddSingleton<IAuthenticationSession>(provider =>
                    provider.GetRequiredService<AuthenticationService>());
            }
            else
            {
                services.AddSingleton<UnConfiguredAuthentication>();
                services.AddSingleton<IAuthenticationSession>(provider =>
                    provider.GetRequiredService<UnConfiguredAuthentication>());
            }

            services.AddSingleton<IAccessTokenProvider>(provider =>
                provider.GetRequiredService<IAuthenticationSession>());

            services.AddSingleton<MusifyApiClient>();
            services.AddSingleton<IMusifyApi>(provider => provider.GetRequiredService<MusifyApiClient>());
            services.AddSingleton(provider => PlaybackDeviceIdentityFactory.Create(
                provider.GetRequiredService<ILoggerFactory>()));
            services.AddSingleton<IPlaybackPresence, PlaybackHubPresence>();
            services.AddSingleton<RemoteQueueClient>();
            services.AddSingleton<IRemoteQueue>(provider => provider.GetRequiredService<RemoteQueueClient>());
            services.AddSingleton(provider => PlayBackFactory.Create(provider.GetRequiredService<ILoggerFactory>()));

            AddViewModelServices(services);
        }

        // Options are bound at concrete call sites so the configuration binding generator can emit AOT-safe code.
        // Consumers inject the options class, not IOptions<T>, so each value is also exposed as a singleton.
        static void AddApiOptions(ServiceCollection services, IConfiguration configuration)
        {
            services
                .AddOptions<MusifyApiOptions>()
                .Bind(configuration.GetSection(MusifyApiOptions.SectionName))
                .PostConfigure(options => options.EnsureTrailingSlash());

            services.AddSingleton<IValidateOptions<MusifyApiOptions>, MusifyApiOptionsValidator>();
            services.AddSingleton(provider => provider.GetRequiredService<IOptions<MusifyApiOptions>>().Value);
        }

        static void AddAppearanceOptions(ServiceCollection services, IConfiguration configuration)
        {
            services
                .AddOptions<AppearanceOptions>()
                .Bind(configuration.GetSection(AppearanceOptions.SectionName));

            services.AddSingleton<IValidateOptions<AppearanceOptions>, AppearanceOptionsValidator>();
            services.AddSingleton(provider => provider.GetRequiredService<IOptions<AppearanceOptions>>().Value);
        }

        static void AddAuthenticationOptions(ServiceCollection services, IConfiguration configuration)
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
            // One long-lived client for the whole app. Recycling pooled connections keeps it aware of DNS changes.
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = _httpConnectionLifetime
            };

            return new HttpClient(handler);
        }

        static void AddViewModelServices(ServiceCollection services)
        {
            services.AddSingleton<SessionState>();
            services.AddSingleton<LibraryStore>();
            services.AddSingleton<TrackLibraryService>();
            services.AddSingleton<PlaylistLibraryService>();
            services.AddSingleton<AlbumLibraryService>();
            services.AddSingleton<MusifyViewModel>();
            services.AddSingleton<ArtworkDownloader>();
            services.AddSingleton<ArtworkLoader>();
        }

        static ServiceCollection CreateServices()
        {
            var services = new ServiceCollection();
            services.AddLogging(builder =>
            {
                builder.AddDebug();
#if DEBUG
                builder.AddFilter("Musify.Native.Core.PlayBack.PlaybackCoordinator", LogLevel.Debug);
                builder.AddConsole();
#endif
            });
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();
            services.AddSingleton<IShellServicesFactory, AvaloniaShellServicesFactory>();
            services.AddSingleton<BackgroundWork>();

            return services;
        }

        // Sign-in is optional: it is on when the Auth section holds at least one value. A partial section is then
        // reported by its validator instead of being silently ignored.
        static bool HasSignInSettings(IConfiguration configuration) => configuration
            .GetSection(NativeAuthOptions.SectionName)
            .GetChildren()
            .Any(setting => !string.IsNullOrWhiteSpace(setting.Value));

        static ServiceProvider BuildContainer(ServiceCollection services) =>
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

                return "A configuration value has an invalid format.";
            }
        }

        static AppComposition Compose(ServiceProvider container)
        {
            var logger = container.GetRequiredService<ILogger<AppComposition>>();
            var isOwnedByComposition = false;

            try
            {
                // The container only disposes singletons it has created, and it creates them on first use. Resolving
                // the shared client here guarantees it is disposed even when no service uses it, as with the test client.
                container.GetRequiredService<HttpClient>();

                var navigationService = container.GetRequiredService<INavigationService>();
                var uiDispatcher = container.GetRequiredService<IUiDispatcher>();
                var shellServicesFactory = container.GetRequiredService<IShellServicesFactory>();

                var viewModel = container.GetRequiredService<MusifyViewModel>();
                var composition = new AppComposition(
                    container,
                    viewModel,
                    navigationService,
                    uiDispatcher,
                    shellServicesFactory,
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
