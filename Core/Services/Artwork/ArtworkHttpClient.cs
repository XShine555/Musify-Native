namespace Musify.Native.Core.Services.Artwork
{
    public sealed class ArtworkHttpClient(HttpClient client) : IDisposable
    {
        public HttpClient Client { get; } = client;

        public void Dispose() => Client.Dispose();
    }
}
