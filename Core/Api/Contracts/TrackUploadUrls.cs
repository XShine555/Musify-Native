namespace Musify.Native.Core.Api.Contracts
{
    sealed record TrackUploadUrls(
        Guid PictureIntentId,
        Guid AudioIntentId,
        string PictureUploadUrl,
        string AudioUploadUrl);
}
