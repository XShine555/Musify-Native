using System.Text.Json.Serialization;

namespace Native.Core.Api.Contracts;

internal sealed record TrackUploadUrls(Guid PictureIntentId, Guid AudioIntentId, string PictureUploadUrl, string AudioUploadUrl);
