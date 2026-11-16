using CommunityToolkit.Mvvm.ComponentModel;
using Native.Core.Mvvm;
using Native.Core.Models;
using System.Collections.ObjectModel;

namespace Native.Core.ViewModels;

public sealed class CollectionViewModel : ObservableObject
{
    private readonly Func<CollectionViewModel, Task> _open;
    private readonly Func<CollectionViewModel, Task> _play;
    private readonly string? _coverUrl;

    public CollectionViewModel(string title, string? subtitle, int? trackCount, Func<CollectionViewModel, Task> open, Func<CollectionViewModel, Task> play, Playlist? playlist = null, Album? album = null, Mix? mix = null, string? coverUrl = null, string? artistName = null)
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
        OpenCommand = new AsyncRelayCommand(() => _open(this));
        PlayCommand = new AsyncRelayCommand(() => _play(this));
    }

    public string Title { get; }
    public string Subtitle { get; }
    public string ArtistName { get; }
    public string? CoverUrl => _coverUrl;
    public int? TrackCount { get; }
    public string TrackCountText => TrackCount is int count ? $"{count} songs" : string.Empty;
    public Playlist? Playlist { get; }
    public Album? Album { get; }
    public Mix? Mix { get; }
    public bool IsPlaylist => Playlist is not null;
    public bool IsAlbum => Album is not null;
    public bool IsMix => Mix is not null;
    public ObservableCollection<TrackViewModel> Tracks { get; } = [];
    public AsyncRelayCommand OpenCommand { get; }
    public AsyncRelayCommand PlayCommand { get; }
}
