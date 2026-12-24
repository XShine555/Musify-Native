using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public sealed partial class LibraryEdits : ObservableObject
    {
        static readonly CompositeFormat _tracksNotAdded = CompositeFormat.Parse(UiText.AlbumTracksNotAddedFormat);

        static readonly CompositeFormat _tracksNotAddedRefreshFailed =
            CompositeFormat.Parse(UiText.AlbumTracksNotAddedRefreshFailedFormat);

        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly LibraryStore _store;

        readonly TrackLibraryService _tracks;

        readonly PlaylistLibraryService _playlists;

        readonly AlbumLibraryService _albums;

        readonly LibraryCatalog _catalog;

        readonly CollectionBrowser _browser;

        readonly INavigationService _navigation;

        readonly IErrorReporter _errors;

        readonly ILoadingScope _loading;

        public LibraryEdits(
            IMusifyApi api,
            SessionState session,
            LibraryStore store,
            TrackLibraryService tracks,
            PlaylistLibraryService playlists,
            AlbumLibraryService albums,
            LibraryCatalog catalog,
            CollectionBrowser browser,
            INavigationService navigation,
            IErrorReporter errors,
            ILoadingScope loading)
        {
            _api = api;
            _session = session;
            _store = store;
            _tracks = tracks;
            _playlists = playlists;
            _albums = albums;
            _catalog = catalog;
            _browser = browser;
            _navigation = navigation;
            _errors = errors;
            _loading = loading;

            _catalog.AccountSwitched += ClearActionMessages;
        }

        public event Action<Track>? TrackChanged;

        public event Action? PlaylistCreated;

        public event Action? AlbumCreated;

        public event Action? AlbumCompleted;

        [ObservableProperty]
        public partial string AlbumActionMessage { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string PlaylistActionMessage { get; private set; } = string.Empty;

        public void ClearActionMessages()
        {
            AlbumActionMessage = string.Empty;
            PlaylistActionMessage = string.Empty;
        }

        public void ResetAlbumCreation() => _albums.ResetCreationBlock();

        public SessionLease CaptureWriteLease(CancellationToken cancellationToken) =>
            _session.Capture(AuthRequirement.Required, cancellationToken);

        public Task<OperationOutcome> CreatePlaylistAsync(
            PlaylistWriteRequest request,
            CancellationToken cancellationToken) =>
            RunPlaylistCreationAsync(lease => _playlists.CreateAsync(lease, request), cancellationToken);

        public Task<OperationOutcome> CreatePlaylistWithCoverAsync(
            string name,
            string? description,
            PlaylistVisibility visibility,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunPlaylistCreationAsync(
                lease => _playlists.CreateWithCoverAsync(lease, name, description, visibility, picture, content),
                cancellationToken);

        public Task<OperationOutcome> ChangePlaylistAsync(
            Guid id,
            ChangePlaylistRequest request,
            CancellationToken cancellationToken) =>
            RunPlaylistChangeAsync(id, lease => _playlists.ChangeAsync(lease, id, request), cancellationToken);

        public Task<OperationOutcome> ChangePlaylistWithCoverAsync(
            Guid id,
            ChangePlaylistRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunPlaylistChangeAsync(
                id,
                lease => _playlists.ChangeWithCoverAsync(lease, id, request, picture, content),
                cancellationToken);

        public async Task<OperationOutcome> DeletePlaylistAsync(Guid id, CancellationToken cancellationToken)
        {
            using var lease = CaptureWriteLease(cancellationToken);

            return await DeletePlaylistAsync(id, lease);
        }

        public Task<OperationOutcome> DeletePlaylistAsync(Guid id, SessionLease lease) => RunWriteWithLeaseAsync(async _ =>
        {
            if (!HasPlaylist(lease, id) || IsCoAuthor(id))
                return;

            lease.ThrowIfStale();
            var collection = _catalog.FindPlaylist(id);
            var refreshError = await _playlists.DeleteAsync(lease, id);
            lease.ThrowIfStale();

            CloseCollection(collection);
            ReportRefreshFailure(refreshError);
        }, lease, lease.Token);

        public Task<OperationOutcome> LeavePlaylistAsync(
            Guid id,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            var userId = lease.UserId;
            if (userId == null || !HasPlaylist(lease, id) || !IsCoAuthor(id))
                return;

            var collection = _catalog.FindPlaylist(id);
            await _api.CoAuthors.RemoveAsync(CoAuthorResource.Playlist, id, userId, lease.Token);
            lease.ThrowIfStale();
            var refresh = await _store.RefreshPlaylistsAsync(lease);
            lease.ThrowIfStale();
            _catalog.ApplyCurrentSnapshot();
            CloseCollection(collection);
            ReportRefreshFailure(refresh.Error);
        }, cancellationToken);

        public Task<OperationOutcome> AddTrackToPlaylistAsync(
            Guid playlistId,
            Guid trackId,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            PlaylistActionMessage = string.Empty;

            var playlist = _catalog.FindPlaylist(playlistId)?.Playlist;
            if (playlist == null || !HasPlaylist(lease, playlistId))
                return;

            await _playlists.AddTrackAsync(lease, playlistId, trackId);
            PlaylistActionMessage = UiTextFormatter.Format(UiText.AddedToPlaylistFormat, playlist.Name);
            await RefreshPlaylistTracksAsync(playlistId, lease);
        }, cancellationToken);

        public Task<OperationOutcome> RemoveTrackFromPlaylistAsync(
            Guid playlistId,
            Guid trackId,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            if (!HasPlaylist(lease, playlistId))
                return;

            await _playlists.RemoveTrackAsync(lease, playlistId, trackId);
            await RefreshPlaylistTracksAsync(playlistId, lease);
        }, cancellationToken);

        public Task<OperationOutcome> AddAlbumToPlaylistAsync(
            Guid albumId,
            Guid playlistId,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            AlbumActionMessage = string.Empty;

            var album = _catalog.FindAlbum(albumId)?.Album
                ?? throw new UserMessageException(UiText.AlbumNoLongerInLibrary);
            var playlist = _catalog.FindPlaylist(playlistId)?.Playlist
                ?? throw new UserMessageException(UiText.PlaylistNoLongerInLibrary);

            var count = await _playlists.AddAlbumAsync(lease, playlistId, albumId);
            AlbumActionMessage = UiTextFormatter.Format(
                count == 0 ? UiText.AlbumAlreadyInPlaylistFormat : UiText.AlbumAddedToPlaylistFormat,
                album.Title,
                playlist.Name);
        }, cancellationToken);

        public Task<OperationOutcome> CreateAlbumWithCoverAsync(
            string title,
            string? description,
            int? year,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            var trackIds = _catalog.MyTracks
                .Where(track => track.IsAlbumTrackSelected)
                .Select(track => track.Id)
                .ToArray();
            var result = await _albums.CreateWithCoverAsync(lease, title, description, year, picture, content, trackIds);
            if (result.OutcomeUnknown)
                throw result.Error ?? new UserMessageException(UiText.AlbumCreationUnconfirmed);

            AlbumCreated?.Invoke();

            if (result.Error != null)
            {
                await ShowIncompleteAlbumAsync(result.Album, lease);
                _catalog.ApplyCurrentSnapshot();
                throw new UserMessageException(DescribeIncompleteAlbum(result.Error, result.RefreshError), result.Error);
            }

            AlbumCompleted?.Invoke();
            _navigation.Navigate(NativeRoute.Albums, recordHistory: true);
            ReportRefreshFailure(result.RefreshError);
        }, cancellationToken);

        public Task<OperationOutcome> UploadTrackAsync(TrackUploadRequest request, CancellationToken cancellationToken) =>
            RunWriteAsync(async lease =>
            {
                var result = await _tracks.UploadAsync(lease, request);
                ReportRefreshFailure(result.RefreshError);
            }, cancellationToken);

        public Task<OperationOutcome> ChangeTrackAsync(
            Guid id,
            ChangeTrackRequest request,
            CancellationToken cancellationToken) =>
            RunTrackChangeAsync(lease => _tracks.ChangeAsync(lease, id, request), cancellationToken);

        public Task<OperationOutcome> ChangeTrackWithCoverAsync(
            Guid id,
            ChangeTrackRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunTrackChangeAsync(
                lease => _tracks.ChangeWithCoverAsync(lease, id, request, picture, content),
                cancellationToken);

        public Task<OperationOutcome> DeleteMusicTrackAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            RunWriteAsync(async lease =>
            {
                if (track.Track.OwnerUserId == lease.UserId)
                    ReportRefreshFailure(await _tracks.DeleteAsync(lease, track.Id));
            }, cancellationToken);

        async Task ShowIncompleteAlbumAsync(Album? album, SessionLease lease)
        {
            var collection = album == null ? null : _catalog.FindAlbum(album.Id);
            if (collection == null)
                _navigation.Navigate(NativeRoute.Albums, recordHistory: true);
            else
                await _browser.OpenAsync(collection, lease);
        }

        static string DescribeIncompleteAlbum(Exception error, Exception? refreshError) => refreshError == null
            ? string.Format(CultureInfo.CurrentCulture, _tracksNotAdded, UserFacingError.Describe(error))
            : string.Format(
                CultureInfo.CurrentCulture,
                _tracksNotAddedRefreshFailed,
                UserFacingError.Describe(refreshError));

        Task<OperationOutcome> RunPlaylistCreationAsync(
            Func<SessionLease, Task<PlaylistWriteResult>> create,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            var result = await create(lease);
            PlaylistCreated?.Invoke();
            ReportRefreshFailure(result.RefreshError);
        }, cancellationToken);

        Task<OperationOutcome> RunPlaylistChangeAsync(
            Guid id,
            Func<SessionLease, Task<PlaylistWriteResult>> change,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            if (!HasPlaylist(lease, id))
                return;

            var result = await change(lease);
            _catalog.ApplyCurrentSnapshot();
            var item = _catalog.FindPlaylist(id);
            if (item == null)
            {
                _store.UpsertPlaylistUnderLease(lease, result.Playlist);
                _catalog.ApplyCurrentSnapshot();
                item = _catalog.FindPlaylist(id)
                    ?? throw new InvalidOperationException("The changed playlist is missing from the catalog.");
            }

            await _browser.OpenAsync(item, lease);
            ReportRefreshFailure(result.RefreshError);
        }, cancellationToken);

        Task<OperationOutcome> RunTrackChangeAsync(
            Func<SessionLease, Task<Track>> change,
            CancellationToken cancellationToken) =>
            RunWriteAsync(async lease =>
            {
                var track = await change(lease);
                TrackChanged?.Invoke(track);
            }, cancellationToken);

        Task<OperationOutcome> RunWriteAsync(Func<SessionLease, Task> action, CancellationToken cancellationToken) =>
            _loading.RunAsync(async loadingToken =>
            {
                using var lease = _session.Capture(AuthRequirement.Required, loadingToken);
                await ApplyWriteAsync(action, lease);
            }, cancellationToken);

        Task<OperationOutcome> RunWriteWithLeaseAsync(
            Func<SessionLease, Task> action,
            SessionLease lease,
            CancellationToken cancellationToken) =>
            _loading.RunAsync(_ => ApplyWriteAsync(action, lease), cancellationToken);

        async Task ApplyWriteAsync(Func<SessionLease, Task> action, SessionLease lease)
        {
            lease.ThrowIfStale();
            if (!_store.IsCurrentFor(lease))
                return;

            await action(lease);
            lease.ThrowIfStale();
            _catalog.ApplyCurrentSnapshot();
        }

        async Task RefreshPlaylistTracksAsync(Guid playlistId, SessionLease lease)
        {
            var refresh = await _store.RefreshPlaylistsAsync(lease);
            lease.ThrowIfStale();
            _catalog.ApplyCurrentSnapshot();
            await ReloadSelectedPlaylistAsync(playlistId, lease);
            ReportRefreshFailure(refresh.Error);
        }

        async Task ReloadSelectedPlaylistAsync(Guid playlistId, SessionLease lease)
        {
            var selected = _browser.Selected;
            if (selected == null || selected.Playlist?.Id != playlistId)
                return;

            var collection = _catalog.FindPlaylist(playlistId) ?? selected;
            await _browser.LoadTracksAsync(collection, lease);
            if (_browser.Selected?.Playlist?.Id == playlistId)
                _browser.Select(collection);
        }

        void CloseCollection(CollectionViewModel? collection)
        {
            if (collection != null)
                _navigation.Forget(new CollectionTarget(collection));

            _browser.Select(null);
            _navigation.Navigate(NativeRoute.Library, recordHistory: true);
        }

        void ReportRefreshFailure(Exception? error)
        {
            if (error != null)
                _errors.Report(error);
        }

        bool HasPlaylist(SessionLease lease, Guid id) =>
            _store.IsCurrentFor(lease)
            && _store.Snapshot.Playlists.Any(item => item.Playlist.Id == id && item.Playlist.Role != ResourceRole.None);

        bool IsCoAuthor(Guid id) =>
            _store.Snapshot.Playlists.Any(item => item.Playlist.Id == id && item.Playlist.Role == ResourceRole.CoAuthor);
    }
}
