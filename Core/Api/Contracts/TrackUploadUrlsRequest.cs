namespace Musify.Native.Core.Api.Contracts
{
    sealed record TrackUploadUrlsRequest(
        string PictureFileType,
        string PictureContentType,
        string AudioFileType,
        string AudioContentType,
        long ExpectedPictureSizeBytes,
        long ExpectedAudioSizeBytes);
}
