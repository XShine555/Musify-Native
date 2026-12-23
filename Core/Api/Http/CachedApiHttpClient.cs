namespace Musify.Native.Core.Api.Http
{
    public sealed class CachedApiHttpClient(HttpClient client) : IDisposable
    {
        public HttpClient Client { get; } = client;

        public void Dispose() => Client.Dispose();
    }
}
