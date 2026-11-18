using System.Text.Json.Serialization;

namespace Native.Core.Api.Contracts;

internal sealed record ListeningProgressRequest(double PlayedSeconds);
