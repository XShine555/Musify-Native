using Microsoft.Extensions.Logging;

namespace Musify.Native.Core.Services.Artwork
{
    public sealed class ArtworkDownloader(HttpClient httpClient, ILogger<ArtworkDownloader> logger)
    {
        public const int MaximumArtworkBytes = 8 * 1024 * 1024;

        const int ReadBufferBytes = 16 * 1024;

        static readonly TimeSpan _downloadTimeout = TimeSpan.FromSeconds(20);

        public async Task<byte[]?> DownloadAsync(string? address, CancellationToken cancellationToken)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || uri.UserInfo.Length > 0)
            {
                return null;
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_downloadTimeout);

            try
            {
                return await ReadAsync(uri, timeout.Token).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is HttpRequestException || exception is IOException)
            {
                logger.LogDebug(exception, "Artwork at {ArtworkAuthority} could not be downloaded.", uri.Authority);
                return null;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("Artwork at {ArtworkAuthority} timed out.", uri.Authority);
                return null;
            }
        }

        async Task<byte[]?> ReadAsync(Uri uri, CancellationToken cancellationToken)
        {
            using var response = await httpClient.GetAsync(
                uri,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            if (response.Content.Headers.ContentLength > MaximumArtworkBytes)
            {
                logger.LogDebug("Artwork at {ArtworkAuthority} is larger than the allowed size.", uri.Authority);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var chunk = new byte[ReadBufferBytes];

            int read;
            while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > MaximumArtworkBytes)
                {
                    logger.LogDebug("Artwork at {ArtworkAuthority} is larger than the allowed size.", uri.Authority);
                    return null;
                }

                await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            }

            return buffer.ToArray();
        }
    }
}
