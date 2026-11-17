using System.Text.Json.Serialization;

using Native.Core.Models;

namespace Native.Core.Api.Contracts;

internal sealed record TrackUploadUrlsRequest(string PictureFileType, string PictureContentType, string AudioFileType, string AudioContentType, long ExpectedPictureSizeBytes, long ExpectedAudioSizeBytes);
