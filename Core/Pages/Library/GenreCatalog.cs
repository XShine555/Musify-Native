using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class GenreCatalog(IMusifyApi api, SessionState session, ILoadingScope loading)
    {
        public BatchedObservableCollection<AvailableGenre> Genres { get; } = [];

        public async Task LoadAsync(CancellationToken cancellationToken)
        {
            if (Genres.Count > 0)
                return;

            await loading.RunAsync(async token =>
            {
                using var lease = session.Capture(AuthRequirement.Optional, token);
                var genres = await api.Tracks.GetAvailableGenresAsync(lease.Token);
                lease.ThrowIfStale();
                Genres.ReplaceAll(genres);
            }, cancellationToken);
        }
    }
}
