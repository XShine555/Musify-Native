using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record RepeatPlaybackSetting([property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackRepeatMode>))] PlaybackRepeatMode Repeat) : PlaybackSetting;
