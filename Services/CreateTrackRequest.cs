using System.Text.Json.Serialization;

using Native.Models;

namespace Native.Services;

internal sealed record CreateTrackRequest(string Title, Guid PictureIntentId, Guid AudioIntentId, IReadOnlyList<string> Tags, bool IsExplicit);
