namespace Native.Models
{
    public sealed record TrackUpdateRequest(string NewTitle, IReadOnlyList<string> NewTags, Guid? NewPictureIntentId);
}
