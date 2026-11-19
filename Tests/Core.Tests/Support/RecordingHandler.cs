using System.Net;
using System.Text;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class RecordingHandler : HttpMessageHandler
    {
        public string Response { get; set; } = "{}";

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public Uri? Address { get; private set; }

        public HttpMethod? Method { get; private set; }

        public string? Body { get; private set; }

        public string? Authorization { get; private set; }

        public int RequestCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            Address = request.RequestUri;
            Method = request.Method;
            Authorization = request.Headers.Authorization?.ToString();
            Body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(Status)
            {
                Content = new StringContent(Response, Encoding.UTF8, "application/json")
            };
        }
    }
}
