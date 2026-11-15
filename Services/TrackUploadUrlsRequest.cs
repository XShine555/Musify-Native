using System.Text.Json.Serialization;

using Native.Models;

namespace Native.Services;

internal sealed record TrackUploadUrlsRequest(string PictureFileType, string PictureContentType, string AudioFileType, string AudioContentType, long ExpectedPictureSizeBytes, long ExpectedAudioSizeBytes);
