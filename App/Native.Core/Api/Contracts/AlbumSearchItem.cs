using System.Text.Json.Serialization;

using Native.Core.Models.Albums;

namespace Native.Core.Api.Contracts;

internal sealed record AlbumSearchItem(Album Album);
