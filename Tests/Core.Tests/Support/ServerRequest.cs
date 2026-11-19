namespace Musify.Native.Core.Tests.Support
{
    /// <summary>One request seen by <see cref="LibraryServer"/>, recorded in arrival order for assertions.</summary>
    public sealed record ServerRequest(HttpMethod Method, string Path, string? Body);
}
