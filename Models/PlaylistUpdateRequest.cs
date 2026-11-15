namespace Native.Models
{
    public sealed record PlaylistUpdateRequest(
        string? NewName,
        string? NewDescription,
        Guid? NewPictureIntentId,
        string? NewVisibility);
}
