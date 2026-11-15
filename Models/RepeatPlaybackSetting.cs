using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record RepeatPlaybackSetting([property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackRepeatMode>))] PlaybackRepeatMode Repeat) : PlaybackSetting;
