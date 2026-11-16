using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Mvvm;
using Native.Core.Services;
using Native.Core.ViewModels;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace Native.Core.Features.Library;

public sealed class LibraryEditorViewModel : ObservableObject
{
    private readonly INavigationService _navigation;
    private readonly Func<bool> _isLoading;
    private readonly Func<IEnumerable<TrackViewModel>> _ownedTracks;
    private readonly Action<CollectionViewModel?> _selectCollection;
    private readonly Func<CollectionViewModel, bool> _canEditPlaylist;
    private readonly Action _resetAlbumCreation;
    private readonly Action _albumCreationBlockChanged;
    private string _playlistName = string.Empty, _playlistDescription = string.Empty, _playlistVisibility = "Private";
    private string _albumTitle = string.Empty, _albumDescription = string.Empty, _uploadTitle = string.Empty, _uploadTags = string.Empty;
    private int? _albumReleaseYear;
    private bool _uploadIsExplicit;
    private NativeRoute _returnRoute = NativeRoute.Library;
    private TrackViewModel? _selectedTrack;

    public LibraryEditorViewModel(INavigationService navigation, Func<bool> isLoading,
        Func<IEnumerable<TrackViewModel>> ownedTracks, Action<CollectionViewModel?> selectCollection,
        Func<CollectionViewModel, bool> canEditPlaylist, Action resetAlbumCreation,
        Action albumCreationBlockChanged)
    {
        _navigation = navigation;
        _isLoading = isLoading;
        _ownedTracks = ownedTracks;
        _selectCollection = selectCollection;
        _canEditPlaylist = canEditPlaylist;
        _resetAlbumCreation = resetAlbumCreation;
        _albumCreationBlockChanged = albumCreationBlockChanged;
        UploadCommand = new RelayCommand(BeginUpload);
        CreatePlaylistCommand = new RelayCommand(BeginPlaylistCreation);
        CreateAlbumCommand = new RelayCommand(BeginAlbumCreation);
        SavePlaylistCommand = new Native.Core.Mvvm.AsyncRelayCommand(() => { PlaylistSaveRequested?.Invoke(); return Task.CompletedTask; },
            () => !_isLoading() && !string.IsNullOrWhiteSpace(PlaylistName));
        CancelEditorCommand = new RelayCommand(() => _navigation.Navigate(_returnRoute, recordHistory: false));
        EditPlaylistCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<CollectionViewModel>(OpenPlaylistEditorAsync,
            collection => collection is not null && _canEditPlaylist(collection));
        EditTrackCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel>(OpenTrackEditorAsync,
            track => track is not null && _ownedTracks().Contains(track));
    }

    public event Action? PlaylistSaveRequested;
    public string PlaylistName { get => _playlistName; set { if (SetProperty(ref _playlistName, value)) SavePlaylistCommand.NotifyCanExecuteChanged(); } }
    public string PlaylistDescription { get => _playlistDescription; set => SetProperty(ref _playlistDescription, value); }
    public string PlaylistVisibility { get => _playlistVisibility; set { if (SetProperty(ref _playlistVisibility, value)) OnPropertyChanged(nameof(PlaylistIsPublic)); } }
    public bool PlaylistIsPublic { get => PlaylistVisibility == "Public"; set => PlaylistVisibility = value ? "Public" : "Private"; }
    public string AlbumTitle { get => _albumTitle; set => SetProperty(ref _albumTitle, value); }
    public string AlbumDescription { get => _albumDescription; set => SetProperty(ref _albumDescription, value); }
    public int? AlbumReleaseYear { get => _albumReleaseYear; set => SetProperty(ref _albumReleaseYear, value); }
    public string UploadTitle { get => _uploadTitle; set => SetProperty(ref _uploadTitle, value); }
    public string UploadTags { get => _uploadTags; set => SetProperty(ref _uploadTags, value); }
    public bool UploadIsExplicit { get => _uploadIsExplicit; set => SetProperty(ref _uploadIsExplicit, value); }
    public TrackViewModel? SelectedTrack { get => _selectedTrack; private set => SetProperty(ref _selectedTrack, value); }
    public RelayCommand UploadCommand { get; }
    public RelayCommand CreatePlaylistCommand { get; }
    public RelayCommand CreateAlbumCommand { get; }
    public Native.Core.Mvvm.AsyncRelayCommand SavePlaylistCommand { get; }
    public RelayCommand CancelEditorCommand { get; }
    public CommunityToolkit.Mvvm.Input.AsyncRelayCommand<CollectionViewModel> EditPlaylistCommand { get; }
    public CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel> EditTrackCommand { get; }

    public void NotifyApplicationLoadingChanged() => SavePlaylistCommand.NotifyCanExecuteChanged();

    public void NotifyLibraryItemsChanged()
    {
        EditPlaylistCommand.NotifyCanExecuteChanged();
        EditTrackCommand.NotifyCanExecuteChanged();
    }

    public void BeginUpload()
    {
        _returnRoute = NativeRoute.Music;
        _navigation.Navigate(NativeRoute.Upload);
    }

    public void OpenPlaylistEditor(CollectionViewModel collection)
    {
        if (collection.Playlist is not { } playlist) return;
        _selectCollection(collection); PlaylistName = playlist.Name; PlaylistDescription = playlist.Description ?? string.Empty;
        PlaylistVisibility = playlist.Visibility; _returnRoute = NativeRoute.Collection; _navigation.Navigate(NativeRoute.PlaylistEditor);
    }
    public void OpenTrackEditor(TrackViewModel track)
    {
        SelectedTrack = track; _returnRoute = NativeRoute.Music; _navigation.Navigate(NativeRoute.TrackEditor);
    }
    public void BeginPlaylistCreation()
    {
        _selectCollection(null); PlaylistName = PlaylistDescription = string.Empty; PlaylistVisibility = "Private";
        _returnRoute = NativeRoute.Library; _navigation.Navigate(NativeRoute.PlaylistEditor);
    }
    public void BeginAlbumCreation()
    {
        _selectCollection(null); AlbumTitle = AlbumDescription = string.Empty; AlbumReleaseYear = null;
        _resetAlbumCreation();
        _albumCreationBlockChanged();
        foreach (var track in _ownedTracks()) track.IsAlbumTrackSelected = false;
        _returnRoute = NativeRoute.Albums; _navigation.Navigate(NativeRoute.AlbumEditor);
    }
    public void FinishPlaylistEdit()
    {
        _selectCollection(null); PlaylistName = PlaylistDescription = string.Empty; _navigation.Navigate(NativeRoute.Library);
    }
    public void ResetForIdentityChange()
    {
        _selectCollection(null); SelectedTrack = null; PlaylistName = PlaylistDescription = string.Empty;
        AlbumTitle = AlbumDescription = UploadTitle = UploadTags = string.Empty; AlbumReleaseYear = null; UploadIsExplicit = false;
        foreach (var track in _ownedTracks()) track.IsAlbumTrackSelected = false;
    }

    public void FinishAlbumCreation()
    {
        AlbumTitle = AlbumDescription = string.Empty;
        AlbumReleaseYear = null;
    }

    private Task OpenPlaylistEditorAsync(CollectionViewModel? collection) { if (collection is not null) OpenPlaylistEditor(collection); return Task.CompletedTask; }
    private Task OpenTrackEditorAsync(TrackViewModel? track) { if (track is not null) OpenTrackEditor(track); return Task.CompletedTask; }
}
