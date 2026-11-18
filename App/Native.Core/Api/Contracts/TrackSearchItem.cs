using System.Text.Json.Serialization;

using Native.Core.Models.Tracks;

namespace Native.Core.Api.Contracts;

internal sealed record TrackSearchItem(Track Track);
