using System.Text.Json.Serialization;
using Native.Core.Models.PlayBack.Contexts;
using Native.Core.Models.PlayBack.Operations;
using Native.Core.Models.PlayBack.Settings;
using Native.Core.Models.PlayBack.Starts;

namespace Native.Core.Models.PlayBack
{
    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
    [JsonSerializable(typeof(PlaybackSnapshot))]
    [JsonSerializable(typeof(PlaybackCommandRequest))]
    [JsonSerializable(typeof(PlaybackOperation))]
    [JsonSerializable(typeof(PlaybackContext))]
    [JsonSerializable(typeof(PlaybackStart))]
    [JsonSerializable(typeof(PlaybackSetting))]
    [JsonSerializable(typeof(PlaybackState))]
    [JsonSerializable(typeof(PlaybackQueueEntry))]
    [JsonSerializable(typeof(PlaybackTrack))]
    [JsonSerializable(typeof(StartPlaybackOperation))]
    [JsonSerializable(typeof(TakeOverPlaybackOperation))]
    [JsonSerializable(typeof(InsertPlaybackOperation))]
    [JsonSerializable(typeof(NextPlaybackOperation))]
    [JsonSerializable(typeof(EndedPlaybackOperation))]
    [JsonSerializable(typeof(PreviousPlaybackOperation))]
    [JsonSerializable(typeof(SelectPlaybackOperation))]
    [JsonSerializable(typeof(RemovePlaybackOperation))]
    [JsonSerializable(typeof(MovePlaybackOperation))]
    [JsonSerializable(typeof(MoveToEndPlaybackOperation))]
    [JsonSerializable(typeof(ClearPlaybackOperation))]
    [JsonSerializable(typeof(SettingsPlaybackOperation))]
    [JsonSerializable(typeof(CheckpointPlaybackOperation))]
    [JsonSerializable(typeof(SeekPlaybackOperation))]
    [JsonSerializable(typeof(SetPlayingPlaybackOperation))]
    [JsonSerializable(typeof(PlaylistPlaybackContext))]
    [JsonSerializable(typeof(AlbumPlaybackContext))]
    [JsonSerializable(typeof(MixPlaybackContext))]
    [JsonSerializable(typeof(FavoritesPlaybackContext))]
    [JsonSerializable(typeof(LibraryPlaybackContext))]
    [JsonSerializable(typeof(TrackPlaybackContext))]
    [JsonSerializable(typeof(SelectionPlaybackContext))]
    [JsonSerializable(typeof(BeginningPlaybackStart))]
    [JsonSerializable(typeof(TrackPlaybackStart))]
    [JsonSerializable(typeof(SourceItemPlaybackStart))]
    [JsonSerializable(typeof(ShufflePlaybackSetting))]
    [JsonSerializable(typeof(RepeatPlaybackSetting))]
    internal partial class PlaybackJsonContext : JsonSerializerContext
    {
    }
}
