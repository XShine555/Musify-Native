using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.ViewModels;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class LibraryEditorViewModel : ObservableObject
    {
        readonly INavigationService _navigation;

        readonly Func<bool> _isLoading;

        readonly Func<IEnumerable<TrackViewModel>> _ownedTracks;

        readonly Action<CollectionViewModel?> _selectCollection;

        readonly Func<CollectionViewModel, bool> _canEditPlaylist;

        readonly Action _resetAlbumCreation;

        readonly Action _albumCreationBlockChanged;

        NativeRoute _returnRoute = NativeRoute.Library;

        public LibraryEditorViewModel(INavigationService navigation, Func<bool> isLoading,
            Func<IEnumerable<TrackViewModel>> ownedTracks, Action<CollectionViewModel?> selectCollection,
            Func<CollectionViewModel, bool> canEditPlaylist, SessionState session, Action resetAlbumCreation,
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
                collection => collection != null && _canEditPlaylist(collection));
            EditTrackCommand = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<TrackViewModel>(OpenTrackEditorAsync,
                track => track != null && session.AccountId == track.Track.OwnerUserId);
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
            var playlist = collection.Playlist;

            if (playlist == null)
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

        Task OpenPlaylistEditorAsync(CollectionViewModel? collection)
        {
            if (collection != null)
                OpenPlaylistEditor(collection);

            return Task.CompletedTask;
        }

        Task OpenTrackEditorAsync(TrackViewModel? track)
        {
            if (track != null)
                OpenTrackEditor(track);

            return Task.CompletedTask;
        }
    }
}
