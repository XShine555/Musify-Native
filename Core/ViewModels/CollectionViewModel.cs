using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.ViewModels
{
    public sealed class CollectionViewModel : ObservableObject
    {
        readonly Func<CollectionViewModel, Task> _open;

        readonly Func<CollectionViewModel, Task> _play;

        readonly string? _coverUrl;

        public CollectionViewModel(
            string title,
            string? subtitle,
            int? trackCount,
            Func<CollectionViewModel, Task> open,
            Func<CollectionViewModel, Task> play,
            Playlist? playlist,
            Album? album,
            Mix? mix,
            string? coverUrl,
            string? artistName)
        {
            Title = title;
            Subtitle = subtitle ?? string.Empty;
            ArtistName = artistName ?? string.Empty;
            TrackCount = trackCount;
            Playlist = playlist;
            Album = album;
            Mix = mix;
            _coverUrl = coverUrl;
            _open = open;
            _play = play;

            OpenCommand = new AsyncRelayCommand(() => _open(this), canExecute: null);
            PlayCommand = new AsyncRelayCommand(() => _play(this), canExecute: null);
        }

        public string Title { get; }

        public string Subtitle { get; }

        public string ArtistName { get; }

        public string? CoverUrl => _coverUrl;

        public int? TrackCount { get; }

        public string TrackCountText => TrackCount.HasValue ? $"{TrackCount.Value} songs" : string.Empty;

        public Playlist? Playlist { get; }

        public Album? Album { get; }

        public Mix? Mix { get; }

        public bool IsPlaylist => Playlist != null;

        public bool IsAlbum => Album != null;

        public bool IsMix => Mix != null;

        public ObservableCollection<TrackViewModel> Tracks { get; } = [];

        public AsyncRelayCommand OpenCommand { get; }

        public AsyncRelayCommand PlayCommand { get; }
    }
}
