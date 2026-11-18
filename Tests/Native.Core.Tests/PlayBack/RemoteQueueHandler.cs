namespace Native.Core.Tests.PlayBack
{
    internal sealed class RemoteQueueHandler : HttpMessageHandler
    {
        private int _requestCount;

        public Func<HttpRequestMessage, int, CancellationToken, Task<HttpResponseMessage>> Handle { private get; set; } =
            (_, _, _) => throw new InvalidOperationException("Configure the test response before sending a request.");

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Handle(request, ++_requestCount, cancellationToken);
    }
}
