namespace Native.Core.Models;

public sealed record PictureUploadRequest(string FileType, string ContentType, long ExpectedSizeBytes);
