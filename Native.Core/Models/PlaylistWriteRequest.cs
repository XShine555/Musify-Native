namespace Native.Core.Models;

public sealed record PlaylistWriteRequest(
    string Name,
    string? Description,
    string Visibility,
    Guid? PictureIntentId);
