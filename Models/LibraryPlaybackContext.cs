using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record LibraryPlaybackContext([property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackLibrarySort>))] PlaybackLibrarySort Sort = PlaybackLibrarySort.Title) : PlaybackContext;
