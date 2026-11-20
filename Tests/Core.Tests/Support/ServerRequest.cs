namespace Musify.Native.Core.Tests.Support
{
    public sealed record ServerRequest(HttpMethod Method, string Path, string? Body);
}
