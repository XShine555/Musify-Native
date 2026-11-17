using System.Text.Json.Serialization;

using Native.Core.Models;

namespace Native.Core.Api.Contracts;

internal sealed record ListeningProgressRequest(double PlayedSeconds);
