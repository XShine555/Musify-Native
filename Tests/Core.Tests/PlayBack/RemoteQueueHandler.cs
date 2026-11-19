namespace Musify.Native.Core.Tests.PlayBack
{
    sealed class RemoteQueueHandler : HttpMessageHandler
    {
        int _requestCount;

        public Func<HttpRequestMessage, int, CancellationToken, Task<HttpResponseMessage>> Handle { private get; set; } =
            (_, _, _) => throw new InvalidOperationException("Configure the test response before sending a request.");

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Handle(request, ++_requestCount, cancellationToken);
    }
}
