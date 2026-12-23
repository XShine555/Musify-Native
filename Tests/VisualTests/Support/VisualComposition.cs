using Microsoft.Extensions.DependencyInjection;
using Musify.Native.App;
using Musify.Native.Core.Api;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.PlayBack.Audio;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;

namespace Musify.Native.VisualTests.Support
{
    static class VisualComposition
    {
        public static AppComposition Create(
            IMusifyApi api,
            IMediaPlayBack playBack,
            IAuthenticationSession authentication,
            IRemoteQueue remoteQueue,
            HttpClient httpClient)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            AppComposition.AddShellServices(services);
            services.AddSingleton<ILayoutPreferences, InMemoryLayoutPreferences>();
            services.AddSingleton<IAudioPreferencesStore, InMemoryAudioPreferencesStore>();

            services.AddSingleton(provider => httpClient);
            services.AddSingleton(api);
            services.AddSingleton(playBack);
            services.AddSingleton(authentication);
            services.AddSingleton(remoteQueue);
            services.AddSingleton<ArtworkDownloader>();
            AppComposition.AddViewModelServices(services);

            return AppComposition.Create(services);
        }
    }
}
