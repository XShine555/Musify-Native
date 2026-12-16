using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.ViewModels
{
    public sealed class CollectionViewModel : ObservableObject
    {
        readonly ICollectionActions _actions;

        readonly CoverSource? _cover;

        public CollectionViewModel(
            string title,
            string? subtitle,
            int? trackCount,
            ICollectionActions actions,
            Playlist? playlist,
            Album? album,
            Mix? mix,
            CoverSource? cover,
            string? artistName)
        {
            Title = title;
            Subtitle = subtitle ?? string.Empty;
            ArtistName = artistName ?? string.Empty;
            TrackCount = trackCount;
            Playlist = playlist;
            Album = album;
            Mix = mix;
            _cover = cover;
            _actions = actions;

            OpenCommand = new AsyncRelayCommand(
                cancellationToken => _actions.OpenAsync(this, cancellationToken));
            PlayCommand = new AsyncRelayCommand(
                cancellationToken => _actions.PlayAsync(this, cancellationToken));
        }

        public string Title { get; }

        public string Subtitle { get; }

        public string ArtistName { get; }

        public CoverSource? Cover => _cover;

        public int? TrackCount { get; }

        public string TrackCountText => TrackCount.HasValue
            ? UiTextFormatter.Count(TrackCount.Value, UiText.SongCountSingularFormat, UiText.SongCountFormat)
            : string.Empty;

        public Playlist? Playlist { get; }

        public Album? Album { get; }

        public Mix? Mix { get; }

        public bool IsPlaylist => Playlist != null;

        public bool IsAlbum => Album != null;

        public bool IsMix => Mix != null;

        public ObservableCollection<TrackViewModel> Tracks { get; } = [];

        public PendingLoad TracksLoad { get; } = new PendingLoad();

        public AsyncRelayCommand OpenCommand { get; }

        public AsyncRelayCommand PlayCommand { get; }
    }
}
