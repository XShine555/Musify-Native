using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.Playback.Operations
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
    [JsonDerivedType(typeof(StartPlaybackOperation), "Start")]
    [JsonDerivedType(typeof(TakeOverPlaybackOperation), "TakeOver")]
    [JsonDerivedType(typeof(TransferPlaybackOperation), "Transfer")]
    [JsonDerivedType(typeof(InsertPlaybackOperation), "Insert")]
    [JsonDerivedType(typeof(NextPlaybackOperation), "Next")]
    [JsonDerivedType(typeof(EndedPlaybackOperation), "Ended")]
    [JsonDerivedType(typeof(PreviousPlaybackOperation), "Previous")]
    [JsonDerivedType(typeof(SelectPlaybackOperation), "Select")]
    [JsonDerivedType(typeof(RemovePlaybackOperation), "Remove")]
    [JsonDerivedType(typeof(MovePlaybackOperation), "Move")]
    [JsonDerivedType(typeof(MoveToEndPlaybackOperation), "MoveToEnd")]
    [JsonDerivedType(typeof(ClearPlaybackOperation), "Clear")]
    [JsonDerivedType(typeof(SettingsPlaybackOperation), "Settings")]
    [JsonDerivedType(typeof(CheckpointPlaybackOperation), "Checkpoint")]
    [JsonDerivedType(typeof(SeekPlaybackOperation), "Seek")]
    [JsonDerivedType(typeof(SetPlayingPlaybackOperation), "SetPlaying")]
    public abstract record PlaybackOperation;
}
