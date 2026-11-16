using System.Text.Json.Serialization;

using Native.Core.Models;

namespace Native.Core.Services;

internal sealed record TrackUploadUrls(Guid PictureIntentId, Guid AudioIntentId, string PictureUploadUrl, string AudioUploadUrl);
