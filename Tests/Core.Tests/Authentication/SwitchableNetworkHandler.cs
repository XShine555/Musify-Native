namespace Musify.Native.Core.Tests.Authentication
{
    sealed class SwitchableNetworkHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        public bool IsOnline { get; set; }

        public string? UnreachablePath { get; set; }

        public CancellationTokenSource? CancelledDuringTokenExchange { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = request.RequestUri?.AbsolutePath;
            if (!IsOnline || path == UnreachablePath)
                throw new HttpRequestException("offline");

            if (path == "/token" && CancelledDuringTokenExchange != null)
                await CancelledDuringTokenExchange.CancelAsync();

            return await base.SendAsync(request, cancellationToken);
        }
    }
}
