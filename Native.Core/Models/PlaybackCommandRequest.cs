using System.Text.Json.Serialization;

namespace Native.Core.Models;

public sealed record PlaybackCommandRequest(Guid CommandId, long ExpectedVersion, Guid DeviceId, PlaybackOperation Operation);
