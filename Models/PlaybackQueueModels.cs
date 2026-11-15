using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record PlaybackSnapshot(long Version, PlaybackState State, IReadOnlyList<PlaybackTrack> Tracks);

public sealed record PlaybackState(
    IReadOnlyList<PlaybackQueueEntry> Items,
    Guid? CurrentEntryId,
    PlaybackContext? Context,
    bool Shuffle,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackRepeatMode>))] PlaybackRepeatMode Repeat,
    Guid? ActiveDeviceId,
    DateTime? UpdatedAt,
    double PositionSeconds,
    long PositionRevision,
    bool IsPlaying);

public sealed record PlaybackQueueEntry(Guid Id, Guid TrackId, Guid? SourceItemId, long OriginalOrder,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackEntryOrigin>))] PlaybackEntryOrigin Origin,
    bool IsPriority = false);

public sealed record PlaybackTrack(Guid Id, string Title, string Artist, string ArtistUserId, double DurationSeconds);

public enum PlaybackRepeatMode { Off, Track, Context }
public enum PlaybackEntryOrigin { Playlist = 1, Album = 2, Mix = 3, Favorites = 4, Library = 5, Track = 6, Selection = 7 }
public enum PlaybackQueuePlacement { Next, End }
public enum PlaybackLibrarySort { None, Title, Newest }

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(PlaylistPlaybackContext), "Playlist")]
[JsonDerivedType(typeof(AlbumPlaybackContext), "Album")]
[JsonDerivedType(typeof(MixPlaybackContext), "Mix")]
[JsonDerivedType(typeof(FavoritesPlaybackContext), "Favorites")]
[JsonDerivedType(typeof(LibraryPlaybackContext), "Library")]
[JsonDerivedType(typeof(TrackPlaybackContext), "Track")]
[JsonDerivedType(typeof(SelectionPlaybackContext), "Selection")]
public abstract record PlaybackContext;
public sealed record PlaylistPlaybackContext(Guid Id) : PlaybackContext;
public sealed record AlbumPlaybackContext(Guid Id) : PlaybackContext;
public sealed record MixPlaybackContext(Guid Id) : PlaybackContext;
public sealed record FavoritesPlaybackContext() : PlaybackContext;
public sealed record LibraryPlaybackContext([property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackLibrarySort>))] PlaybackLibrarySort Sort = PlaybackLibrarySort.Title) : PlaybackContext;
public sealed record TrackPlaybackContext(Guid Id) : PlaybackContext;
public sealed record SelectionPlaybackContext(IReadOnlyList<Guid> TrackIds) : PlaybackContext;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(BeginningPlaybackStart), "Beginning")]
[JsonDerivedType(typeof(TrackPlaybackStart), "Track")]
[JsonDerivedType(typeof(SourceItemPlaybackStart), "SourceItem")]
public abstract record PlaybackStart;
public sealed record BeginningPlaybackStart() : PlaybackStart;
public sealed record TrackPlaybackStart(Guid TrackId) : PlaybackStart;
public sealed record SourceItemPlaybackStart(Guid SourceItemId) : PlaybackStart;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ShufflePlaybackSetting), "Shuffle")]
[JsonDerivedType(typeof(RepeatPlaybackSetting), "Repeat")]
public abstract record PlaybackSetting;
public sealed record ShufflePlaybackSetting(bool Shuffle) : PlaybackSetting;
public sealed record RepeatPlaybackSetting([property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackRepeatMode>))] PlaybackRepeatMode Repeat) : PlaybackSetting;

public sealed record PlaybackCommandRequest(Guid CommandId, long ExpectedVersion, Guid DeviceId, PlaybackOperation Operation);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(StartPlaybackOperation), "Start")]
[JsonDerivedType(typeof(TakeOverPlaybackOperation), "TakeOver")]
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
public sealed record StartPlaybackOperation(PlaybackContext Context, PlaybackStart Start, bool Shuffle = false) : PlaybackOperation;
public sealed record TakeOverPlaybackOperation() : PlaybackOperation;
public sealed record InsertPlaybackOperation(PlaybackContext Context, [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackQueuePlacement>))] PlaybackQueuePlacement Placement) : PlaybackOperation;
public sealed record NextPlaybackOperation(Guid ExpectedEntryId) : PlaybackOperation;
public sealed record EndedPlaybackOperation(Guid ExpectedEntryId) : PlaybackOperation;
public sealed record PreviousPlaybackOperation() : PlaybackOperation;
public sealed record SelectPlaybackOperation(Guid EntryId) : PlaybackOperation;
public sealed record RemovePlaybackOperation(Guid EntryId) : PlaybackOperation;
public sealed record MovePlaybackOperation(Guid EntryId, Guid BeforeEntryId) : PlaybackOperation;
public sealed record MoveToEndPlaybackOperation(Guid EntryId) : PlaybackOperation;
public sealed record ClearPlaybackOperation() : PlaybackOperation;
public sealed record SettingsPlaybackOperation(IReadOnlyList<PlaybackSetting> Changes) : PlaybackOperation;
public sealed record CheckpointPlaybackOperation(Guid ExpectedEntryId, double PositionSeconds, bool IsPlaying) : PlaybackOperation;
public sealed record SeekPlaybackOperation(Guid ExpectedEntryId, double PositionSeconds) : PlaybackOperation;
public sealed record SetPlayingPlaybackOperation(Guid ExpectedEntryId, bool IsPlaying) : PlaybackOperation;
