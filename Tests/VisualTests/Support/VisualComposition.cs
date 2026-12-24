using Microsoft.Extensions.DependencyInjection;
using Musify.Native.App;
using Musify.Native.Core.Api;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.PlayBack.Audio;
using Musify.Native.Core.PlayBack.MediaSession;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.VisualTests.Support
{
    static class VisualComposition
    {
        public static VisualApp Create(
            IMusifyApi api,
            IMediaPlayBack playBack,
            IAuthenticationSession authentication,
            IRemoteQueue remoteQueue,
            HttpClient httpClient)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            AppComposition.AddShellServices(services);
            services.AddSingleton<IAudioPreferencesStore, InMemoryAudioPreferencesStore>();

            services.AddSingleton(provider => httpClient);
            services.AddSingleton(api);
            services.AddSingleton(playBack);
            services.AddSingleton(authentication);
            services.AddSingleton(remoteQueue);
            services.AddSingleton(ViewportLimits.Unlimited);
            services.AddSingleton<IMediaSessionPresenter, NoMediaSessionPresenter>();
            services.AddSingleton<ArtworkDownloader>();
            AppComposition.AddViewModelServices(services);

            TestViewModels? viewModels = null;
            services.AddSingleton<ILayoutPreferences>(provider =>
            {
                viewModels = new TestViewModels(provider);

                return new InMemoryLayoutPreferences();
            });
            var composition = AppComposition.Create(services);

            return new VisualApp(
                composition,
                viewModels ?? throw new InvalidOperationException("The composition did not create its layout preferences."));
        }
    }
}
