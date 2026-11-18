using System.Text.Json.Serialization;
using Native.Core.Models.Albums;
using Native.Core.Models.Mixes;
using Native.Core.Models.Playlists;
using Native.Core.Models.Tracks;

namespace Native.Core.Models.PlayBack;

public enum PlaybackEntryOrigin { Playlist = 1, Album = 2, Mix = 3, Favorites = 4, Library = 5, Track = 6, Selection = 7 }
