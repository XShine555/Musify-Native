namespace Native.Core.Models;

public sealed record UploadAsset(string Name, string FileType, string ContentType, long SizeBytes, Func<Task<Stream>> OpenRead);
