namespace Musify.Native.Core.Models.Uploads
{
    public sealed record UploadAsset(
        string Name,
        string FileType,
        string ContentType,
        long SizeBytes,
        Func<Task<Stream>> OpenRead);
}
