using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class LibraryEditorViewModel : ObservableObject
    {
        readonly INavigationService _navigation;

        readonly ILibraryEditorHost _host;

        NavigationTarget _returnTarget = new NavigationTarget(NativeRoute.Library);

        public LibraryEditorViewModel(
            INavigationService navigation,
            ILibraryEditorHost host,
            SessionState session,
            PlaylistEditorViewModel playlist,
            AlbumEditorViewModel album,
            TrackEditorViewModel track)
        {
            Playlist = playlist;
            Album = album;
            Track = track;
            _navigation = navigation;
            _host = host;

            UploadCommand = new RelayCommand(BeginUpload);
            CreatePlaylistCommand = new RelayCommand(BeginPlaylistCreation);
            CreateAlbumCommand = new RelayCommand(BeginAlbumCreation);
            CancelEditorCommand = new RelayCommand(() =>
            {
                if (_navigation.CurrentRoute != NativeRoute.TrackEditor || !Track.IsSaving)
                    _navigation.Navigate(_returnTarget, recordHistory: false);
            });
            CancelAlbumCommand = new RelayCommand(() =>
            {
                Album.ClearSongSelection();
                Album.ResetForCreation();
                CancelEditorCommand.Execute(null);
            });
            EditPlaylistCommand = new AsyncRelayCommand<CollectionViewModel>(
                OpenPlaylistEditorAsync,
                collection => collection != null && _host.CanEditPlaylist(collection));
            EditTrackCommand = new AsyncRelayCommand<TrackViewModel>(
                OpenTrackEditorAsync,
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

        public AsyncRelayCommand<CollectionViewModel> EditPlaylistCommand { get; }

        public AsyncRelayCommand<TrackViewModel> EditTrackCommand { get; }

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
            _returnTarget = new NavigationTarget(NativeRoute.Music);
            _navigation.Navigate(NativeRoute.Upload, recordHistory: true);
        }

        public void OpenPlaylistEditor(CollectionViewModel collection)
        {
            var playlist = collection.Playlist;

            if (playlist == null)
                return;

            _host.SelectCollection(collection);
            Playlist.LoadPlaylist(playlist);
            _returnTarget = new CollectionTarget(collection);
            _navigation.Navigate(NativeRoute.PlaylistEditor, recordHistory: true);
        }

        public void OpenTrackEditor(TrackViewModel track)
        {
            Track.Load(track);
            _returnTarget = new NavigationTarget(NativeRoute.Music);
            _navigation.Navigate(NativeRoute.TrackEditor, recordHistory: true);
        }

        public void BeginPlaylistCreation()
        {
            _host.SelectCollection(null);
            Playlist.ResetForCreation();
            _returnTarget = new NavigationTarget(NativeRoute.Library);
            _navigation.Navigate(NativeRoute.PlaylistEditor, recordHistory: true);
        }

        public void BeginAlbumCreation()
        {
            _host.SelectCollection(null);
            Album.ResetForCreation();
            _host.ResetAlbumCreation();

            Album.ClearSongSelection();

            _returnTarget = new NavigationTarget(NativeRoute.Albums);
            _navigation.Navigate(NativeRoute.AlbumEditor, recordHistory: true);
        }

        public void FinishPlaylistEdit()
        {
            _host.SelectCollection(null);
            Playlist.ResetForCreation();
            _navigation.Navigate(NativeRoute.Library, recordHistory: true);
        }

        public void ResetForIdentityChange()
        {
            _host.SelectCollection(null);
            Track.Clear();
            Playlist.ResetForCreation();
            Album.ResetForCreation();

            Album.ClearSongSelection();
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
