using System.Text.Json.Serialization;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Models.PlayBack.Settings;
using Musify.Native.Core.Models.PlayBack.Starts;

namespace Musify.Native.Core.Models.PlayBack
{
    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
    [JsonSerializable(typeof(PlayBackSnapshot))]
    [JsonSerializable(typeof(PlayBackCommandRequest))]
    [JsonSerializable(typeof(PlayBackOperation))]
    [JsonSerializable(typeof(PlayBackContext))]
    [JsonSerializable(typeof(PlayBackStart))]
    [JsonSerializable(typeof(PlayBackSetting))]
    [JsonSerializable(typeof(PlayBackState))]
    [JsonSerializable(typeof(PlayBackQueueEntry))]
    [JsonSerializable(typeof(PlayBackTrack))]
    [JsonSerializable(typeof(StartPlayBackOperation))]
    [JsonSerializable(typeof(TakeOverPlayBackOperation))]
    [JsonSerializable(typeof(TransferPlayBackOperation))]
    [JsonSerializable(typeof(PlayBackDevice))]
    [JsonSerializable(typeof(IReadOnlyList<PlayBackDevice>))]
    [JsonSerializable(typeof(RegisterPlayBackDeviceRequest))]
    [JsonSerializable(typeof(Guid))]
    [JsonSerializable(typeof(long))]
    [JsonSerializable(typeof(InsertPlayBackOperation))]
    [JsonSerializable(typeof(NextPlayBackOperation))]
    [JsonSerializable(typeof(EndedPlayBackOperation))]
    [JsonSerializable(typeof(PreviousPlayBackOperation))]
    [JsonSerializable(typeof(SelectPlayBackOperation))]
    [JsonSerializable(typeof(RemovePlayBackOperation))]
    [JsonSerializable(typeof(MovePlayBackOperation))]
    [JsonSerializable(typeof(MoveToEndPlayBackOperation))]
    [JsonSerializable(typeof(ClearPlayBackOperation))]
    [JsonSerializable(typeof(SettingsPlayBackOperation))]
    [JsonSerializable(typeof(CheckpointPlayBackOperation))]
    [JsonSerializable(typeof(SeekPlayBackOperation))]
    [JsonSerializable(typeof(SetPlayingPlayBackOperation))]
    [JsonSerializable(typeof(PlaylistPlayBackContext))]
    [JsonSerializable(typeof(AlbumPlayBackContext))]
    [JsonSerializable(typeof(MixPlayBackContext))]
    [JsonSerializable(typeof(FavoritesPlayBackContext))]
    [JsonSerializable(typeof(LibraryPlayBackContext))]
    [JsonSerializable(typeof(TrackPlayBackContext))]
    [JsonSerializable(typeof(SelectionPlayBackContext))]
    [JsonSerializable(typeof(BeginningPlayBackStart))]
    [JsonSerializable(typeof(TrackPlayBackStart))]
    [JsonSerializable(typeof(SourceItemPlayBackStart))]
    [JsonSerializable(typeof(ShufflePlayBackSetting))]
    [JsonSerializable(typeof(RepeatPlayBackSetting))]
    partial class PlayBackJsonContext : JsonSerializerContext
    {
    }
}
