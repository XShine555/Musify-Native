using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record PlaybackTrack(Guid Id, string Title, string Artist, string ArtistUserId, double DurationSeconds);
