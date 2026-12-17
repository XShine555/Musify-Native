namespace Musify.Native.Core.Api.Http
{
    // The client for presigned object storage uploads. It is separate from the API client because storage is another
    // host that must never see the API's credentials or base address.
    public sealed class StorageHttpClient(HttpClient client) : IDisposable
    {
        public HttpClient Client { get; } = client;

        public void Dispose() => Client.Dispose();
    }
}
