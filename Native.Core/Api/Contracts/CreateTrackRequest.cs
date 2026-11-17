using System.Text.Json.Serialization;

using Native.Core.Models;

namespace Native.Core.Api.Contracts;

internal sealed record CreateTrackRequest(string Title, Guid PictureIntentId, Guid AudioIntentId, IReadOnlyList<string> Tags, bool IsExplicit);
