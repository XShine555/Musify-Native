using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack.Operations
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
    [JsonDerivedType(typeof(StartPlayBackOperation), "Start")]
    [JsonDerivedType(typeof(TakeOverPlayBackOperation), "TakeOver")]
    [JsonDerivedType(typeof(TransferPlayBackOperation), "Transfer")]
    [JsonDerivedType(typeof(InsertPlayBackOperation), "Insert")]
    [JsonDerivedType(typeof(NextPlayBackOperation), "Next")]
    [JsonDerivedType(typeof(EndedPlayBackOperation), "Ended")]
    [JsonDerivedType(typeof(PreviousPlayBackOperation), "Previous")]
    [JsonDerivedType(typeof(SelectPlayBackOperation), "Select")]
    [JsonDerivedType(typeof(RemovePlayBackOperation), "Remove")]
    [JsonDerivedType(typeof(MovePlayBackOperation), "Move")]
    [JsonDerivedType(typeof(MoveToEndPlayBackOperation), "MoveToEnd")]
    [JsonDerivedType(typeof(ClearPlayBackOperation), "Clear")]
    [JsonDerivedType(typeof(SettingsPlayBackOperation), "Settings")]
    [JsonDerivedType(typeof(CheckpointPlayBackOperation), "Checkpoint")]
    [JsonDerivedType(typeof(SeekPlayBackOperation), "Seek")]
    [JsonDerivedType(typeof(SetPlayingPlayBackOperation), "SetPlaying")]
    public abstract record PlayBackOperation;
}
