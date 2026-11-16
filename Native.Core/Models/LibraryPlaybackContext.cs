using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record LibraryPlaybackContext([property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackLibrarySort>))] PlaybackLibrarySort Sort = PlaybackLibrarySort.Title) : PlaybackContext;
