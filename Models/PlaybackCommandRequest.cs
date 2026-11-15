using System.Text.Json.Serialization;

namespace Native.Models;

public sealed record PlaybackCommandRequest(Guid CommandId, long ExpectedVersion, Guid DeviceId, PlaybackOperation Operation);
