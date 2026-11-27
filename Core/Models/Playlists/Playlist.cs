using Musify.Native.Core.Models.CoAuthors;

namespace Musify.Native.Core.Models.Playlists
{
    public sealed record Playlist(
        Guid Id,
        string Name,
        string? Description,
        string? SmallImageKeyName,
        string? MediumImageKeyName,
        string? LargeImageKeyName,
        PlaylistVisibility Visibility,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        IReadOnlyList<Guid> CoverTrackIds)
    {
        readonly IReadOnlyList<CoAuthor>? _coAuthors;

        public int? TrackCount { get; init; }

        public IReadOnlyList<CoAuthor> CoAuthors
        {
            get => _coAuthors ?? [];
            init => _coAuthors = value;
        }

        public ResourceRole Role { get; init; }
    }
}
