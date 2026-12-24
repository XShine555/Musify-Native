using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Api.Endpoints
{
    public sealed class PlayBackApi(
        HttpClient httpClient,
        StorageHttpClient storage,
        MusifyApiOptions options,
        IAccessTokenProvider tokenProvider,
        ILoggerFactory loggerFactory)
    {
        const string QueuePath = "playback/queue";

        readonly MusifyApiHttp _http = new MusifyApiHttp(
            httpClient,
            storage,
            options,
            tokenProvider,
            loggerFactory.CreateLogger<MusifyApiHttp>());

        readonly ILogger<PlayBackApi> _logger = loggerFactory.CreateLogger<PlayBackApi>();

        public Task<PlayBackSnapshot> GetQueueAsync(CancellationToken cancellationToken) =>
            _http.GetAsync<PlayBackSnapshot>(QueuePath, AuthRequirement.RequiredWithToken, cancellationToken);

        public async Task<IReadOnlyList<PlayBackDevice>> GetDevicesAsync(CancellationToken cancellationToken)
        {
            var devices = await _http.GetAsync<IReadOnlyList<PlayBackDevice>>(
                "playback/devices",
                AuthRequirement.RequiredWithToken,
                cancellationToken).ConfigureAwait(false);

            if (devices.Any(device => device == null || string.IsNullOrWhiteSpace(device.Name)))
                throw new InvalidDataException("The playback devices response contained an invalid device.");

            return devices;
        }

        public Task<PlayBackSnapshot> ExecuteAsync(
            PlayBackCommandRequest command,
            CancellationToken cancellationToken) =>
            RetryUncertainDeliveryAsync(
                () => _http.PostAsync<PlayBackSnapshot, PlayBackCommandRequest>(
                    $"{QueuePath}/commands",
                    command,
                    AuthRequirement.RequiredWithToken,
                    cancellationToken),
                cancellationToken);

        public Task SaveCheckpointAsync(PlayBackCommandRequest command, CancellationToken cancellationToken) =>
            RetryUncertainDeliveryAsync(
                async () =>
                {
                    await _http.SendJsonNoContentAsync(
                        HttpMethod.Post,
                        $"{QueuePath}/checkpoint",
                        command,
                        AuthRequirement.RequiredWithToken,
                        cancellationToken).ConfigureAwait(false);

                    return true;
                },
                cancellationToken);

        async Task<T> RetryUncertainDeliveryAsync<T>(Func<Task<T>> send, CancellationToken cancellationToken)
        {
            try
            {
                return await send().ConfigureAwait(false);
            }
            catch (Exception exception)
                when (IsUncertainDelivery(exception) && !cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(
                    "A playback command failed on the first attempt with {ExceptionType} and is retried.",
                    exception.GetType().Name);
            }

            return await send().ConfigureAwait(false);
        }

        static bool IsUncertainDelivery(Exception exception) =>
            exception is OperationCanceledException
            || exception is IOException
            || (exception is HttpRequestException && exception is not MusifyApiException);
    }
}
