using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.PlayBack.Streams
{
    public sealed class TrackStreamResolver(IMusifyApi api)
    {
        public async Task<PlayableStream> ResolveAsync(
            Guid trackId,
            bool isAnonymous,
            CancellationToken cancellationToken)
        {
            var anonymousLimitSeconds = isAnonymous
                ? await ReadAnonymousLimitSecondsAsync(cancellationToken)
                : double.PositiveInfinity;
            var stream = await api.Tracks.GetTrackStreamAsync(trackId, cancellationToken);
            var previewSeconds = Math.Min(
                stream.PreviewDurationSeconds ?? double.PositiveInfinity,
                anonymousLimitSeconds);

            return new PlayableStream(
                BuildAddress(stream),
                double.IsFinite(previewSeconds) ? previewSeconds : 0,
                stream.ListenId);
        }

        async Task<double> ReadAnonymousLimitSecondsAsync(CancellationToken cancellationToken)
        {
            var config = await api.Listening.GetPlayBackConfigAsync(cancellationToken);
            if (!config.AllowAnonymousListening)
                throw new UserMessageException(UiText.SignInToListen);

            if (config.AnonymousFragmentSeconds < 0)
                throw new InvalidDataException("The Musify API returned an invalid anonymous playback limit.");

            return config.AnonymousFragmentSeconds == 0
                ? double.PositiveInfinity
                : config.AnonymousFragmentSeconds;
        }

        static Uri BuildAddress(TrackStream stream)
        {
            var builder = new UriBuilder(stream.ManifestUrl);
            var query = builder.Query.TrimStart('?');
            var ticket = $"t={Uri.EscapeDataString(stream.Ticket)}";
            builder.Query = string.IsNullOrEmpty(query) ? ticket : $"{query}&{ticket}";

            return builder.Uri;
        }
    }
}
