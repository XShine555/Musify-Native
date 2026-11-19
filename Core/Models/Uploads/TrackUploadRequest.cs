namespace Musify.Native.Core.Models.Uploads
{
    public sealed record TrackUploadRequest(
        string Title,
        IReadOnlyList<string> Tags,
        bool IsExplicit,
        string PictureFileType,
        string PictureContentType,
        long PictureSizeBytes,
        Stream PictureContent,
        string AudioFileType,
        string AudioContentType,
        long AudioSizeBytes,
        Stream AudioContent);
}
