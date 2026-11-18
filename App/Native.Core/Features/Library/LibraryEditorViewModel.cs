using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Features.Editors;
using Native.Core.Models.Albums;
using Native.Core.Models.Playlists;
using Native.Core.Models.Tracks;
using Native.Core.Services.Navigation;
using Native.Core.Shared;
using Native.Core.ViewModels;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace Native.Core.Features.Library
{
    public sealed class LibraryEditorViewModel : ObservableObject
    {
        private readonly INavigationService _navigation;

        private readonly Func<bool> _isLoading;

        private readonly Func<IEnumerable<TrackViewModel>> _ownedTracks;

        private readonly Action<CollectionViewModel?> _selectCollection;

        private readonly Func<CollectionViewModel, bool> _canEditPlaylist;

        private readonly Action _resetAlbumCreation;

        private readonly Action _albumCreationBlockChanged;

        private NativeRoute _returnRoute = NativeRoute.Library;

        public LibraryEditorViewModel(INavigationService navigation, Func<bool> isLoading,
            Func<IEnumerable<TrackViewModel>> ownedTracks, Action<CollectionViewModel?> selectCollection,
            Func<CollectionViewModel, bool> canEditPlaylist, Action resetAlbumCreation,
            Action albumCreationBlockChanged, PlaylistEditorViewModel playlist, AlbumEditorViewModel album,
            TrackEditorViewModel track)
        {
            Playlist = playlist;
            Album = album;
            Track = track;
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
            CancelEditorCommand = new RelayCommand(() => _navigation.Navigate(_returnRoute, recordHistory: false));
            CancelAlbumCommand = new RelayCommand(() =>
            {
                Album.ClearSongSelection();
                Album.ResetForCreation();
                CancelEditorCommand.Execute(null);
            });
            EditPlaylistCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<CollectionViewModel>(
                OpenPlaylistEditorAsync,
                collection => collection is not null && _canEditPlaylist(collection));
            EditTrackCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel>(OpenTrackEditorAsync,
                track => track is not null && _ownedTracks().Contains(track));
        }

        public PlaylistEditorViewModel Playlist { get; }

        public AlbumEditorViewModel Album { get; }

        public TrackEditorViewModel Track { get; }

        public TrackViewModel? SelectedTrack => Track.Track;

        public RelayCommand UploadCommand { get; }

        public RelayCommand CreatePlaylistCommand { get; }

        public RelayCommand CreateAlbumCommand { get; }

        public RelayCommand CancelEditorCommand { get; }

        public RelayCommand CancelAlbumCommand { get; }

        public CommunityToolkit.Mvvm.Input.AsyncRelayCommand<CollectionViewModel> EditPlaylistCommand { get; }

        public CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel> EditTrackCommand { get; }

        public void NotifyApplicationLoadingChanged()
        {
            Playlist.NotifyLoadingChanged();
            Album.NotifyLoadingChanged();
            Track.NotifyLoadingChanged();
        }

        public void NotifyLibraryItemsChanged()
        {
            EditPlaylistCommand.NotifyCanExecuteChanged();
            EditTrackCommand.NotifyCanExecuteChanged();
        }

        public void BeginUpload()
        {
            _returnRoute = NativeRoute.Music;
            _navigation.Navigate(NativeRoute.Upload, recordHistory: true);
        }

        public void OpenPlaylistEditor(CollectionViewModel collection)
        {
            if (collection.Playlist is not { } playlist)
                return;

            _selectCollection(collection);
            Playlist.LoadPlaylist(playlist);
            _returnRoute = NativeRoute.Collection;
            _navigation.Navigate(NativeRoute.PlaylistEditor, recordHistory: true);
        }

        public void OpenTrackEditor(TrackViewModel track)
        {
            Track.Load(track);
            _returnRoute = NativeRoute.Music;
            _navigation.Navigate(NativeRoute.TrackEditor, recordHistory: true);
        }

        public void BeginPlaylistCreation()
        {
            _selectCollection(null);
            Playlist.ResetForCreation();
            _returnRoute = NativeRoute.Library;
            _navigation.Navigate(NativeRoute.PlaylistEditor, recordHistory: true);
        }

        public void BeginAlbumCreation()
        {
            _selectCollection(null);
            Album.ResetForCreation();
            _resetAlbumCreation();
            _albumCreationBlockChanged();

            foreach (var track in _ownedTracks())
                track.IsAlbumTrackSelected = false;

            _returnRoute = NativeRoute.Albums;
            _navigation.Navigate(NativeRoute.AlbumEditor, recordHistory: true);
        }

        public void FinishPlaylistEdit()
        {
            _selectCollection(null);
            Playlist.ResetForCreation();
            _navigation.Navigate(NativeRoute.Library, recordHistory: true);
        }

        public void ResetForIdentityChange()
        {
            _selectCollection(null);
            Track.Clear();
            Playlist.ResetForCreation();
            Album.ResetForCreation();

            foreach (var track in _ownedTracks())
                track.IsAlbumTrackSelected = false;
        }

        public void FinishAlbumCreation() => Album.ResetForCreation();

        private Task OpenPlaylistEditorAsync(CollectionViewModel? collection)
        {
            if (collection is not null)
                OpenPlaylistEditor(collection);

            return Task.CompletedTask;
        }

        private Task OpenTrackEditorAsync(TrackViewModel? track)
        {
            if (track is not null)
                OpenTrackEditor(track);

            return Task.CompletedTask;
        }
    }
}
