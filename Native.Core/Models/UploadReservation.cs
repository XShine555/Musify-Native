namespace Native.Core.Models;

public sealed record UploadReservation(Guid IntentId, string UploadUrl, string ContentType, int ExpiresInSeconds);
