namespace Musify.Native.Core.Models.Uploads
{
    public sealed record UploadReservation(Guid IntentId, string UploadUrl, string ContentType, int ExpiresInSeconds);
}
