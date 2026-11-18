using System.Net;
using System.Text;
using Native.Core.Models.Mixes;
using Native.Core.Models.Tracks;
using Native.Core.Tests.Support;

namespace Native.Core.Tests.Features.Home
{
    internal sealed class HomeHandler(IReadOnlyList<Track> history, IReadOnlyList<Mix> mixes) : HttpMessageHandler
    {
        private int _historyRequests;

        public IReadOnlyList<Track>? FirstHistoryTracks { get; init; }

        public TaskCompletionSource? FirstHistoryRequested { get; init; }

        public Task? FirstHistoryGate { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            string body;
            if (path.EndsWith("/listening-history", StringComparison.Ordinal))
            {
                var call = Interlocked.Increment(ref _historyRequests);
                if (call == 1 && FirstHistoryGate is not null)
                {
                    FirstHistoryRequested?.TrySetResult();
                    await FirstHistoryGate.WaitAsync(cancellationToken);
                }

                body = SerializeTracks(call == 1 && FirstHistoryTracks is not null ? FirstHistoryTracks : history);
            }
            else if (path.EndsWith("/listening-stats", StringComparison.Ordinal))
            {
                body = "{\"tracksThisWeek\":3,\"secondsThisWeek\":3660,\"streakDays\":4}";
            }
            else if (path == "/api/mixes")
            {
                body = "[" + string.Join(",", mixes.Select(mix =>
                    $$"""{"id":"{{mix.Id:D}}","title":"{{mix.Title}}","subtitle":"{{mix.Subtitle}}","itemCount":{{mix.ItemCount}},"items":[]}"""))
                        + "]";
            }
            else
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }

        private static string SerializeTracks(IEnumerable<Track> tracks) => "[" + string.Join(",", tracks.Select(track =>
            $$"""{"id":"{{track.Id:D}}","title":"{{track.Title}}","artist":"{{track.Artist}}","audioStatus":"{{track.AudioStatus}}","duration":{{track.Duration}},"listensCount":{{track.ListensCount}},"createdAt":"{{track.CreatedAt:O}}","updatedAt":"{{track.UpdatedAt:O}}","ownerUserId":"{{track.OwnerUserId}}","tags":[],"isExplicit":{{track.IsExplicit.ToString().ToLowerInvariant()}}}""")) + "]";
    }
}
