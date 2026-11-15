using System.Text.Json.Serialization;

using Native.Models;

namespace Native.Services;

internal sealed record TrackUploadUrls(Guid PictureIntentId, Guid AudioIntentId, string PictureUploadUrl, string AudioUploadUrl);
