using System.Text.Json.Serialization;

using Native.Core.Models;

namespace Native.Core.Services;

internal sealed record ListeningProgressRequest(double PlayedSeconds);
