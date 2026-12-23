using System.Net.Http.Headers;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Services.Artwork
{
    public sealed class ArtworkAuthorizationHandler(IAccessTokenProvider tokenProvider, MusifyApiOptions options)
        : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.RequestUri != null && options.BaseAddress.IsBaseOf(request.RequestUri))
                await AttachAccessTokenAsync(request, cancellationToken).ConfigureAwait(false);

            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        async Task AttachAccessTokenAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var accessToken = await tokenProvider.GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(accessToken))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }
    }
}
