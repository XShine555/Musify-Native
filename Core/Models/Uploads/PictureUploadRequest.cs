namespace Musify.Native.Core.Models.Uploads
{
    public sealed record PictureUploadRequest(string FileType, string ContentType, long ExpectedSizeBytes);
}
