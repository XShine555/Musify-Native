using System.Text.Json.Serialization;

using Native.Models;

namespace Native.Services;

internal sealed record ListeningProgressRequest(double PlayedSeconds);
