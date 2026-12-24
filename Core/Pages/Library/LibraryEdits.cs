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
    public sealed partial class LibraryEdits(
        IMusifyApi api,
        SessionState session,
        LibraryStore store,
        TrackLibraryService tracks,
        PlaylistLibraryService playlists,
        AlbumLibraryService albums,
        INavigationService navigation,
        IErrorReporter errors,
        ILoadingScope loading,
        ILibraryEditTarget target)
        : ObservableObject
    {
        static readonly CompositeFormat _tracksNotAdded = CompositeFormat.Parse(UiText.AlbumTracksNotAddedFormat);

        static readonly CompositeFormat _tracksNotAddedRefreshFailed =
            CompositeFormat.Parse(UiText.AlbumTracksNotAddedRefreshFailedFormat);

        public event Action<Track>? TrackChanged;

        [ObservableProperty]
        public partial string AlbumActionMessage { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string PlaylistActionMessage { get; private set; } = string.Empty;

        public void ClearActionMessages()
        {
            AlbumActionMessage = string.Empty;
            PlaylistActionMessage = string.Empty;
        }

        public void ResetAlbumCreation() => albums.ResetCreationBlock();

        public SessionLease CaptureWriteLease(CancellationToken cancellationToken) =>
            session.Capture(AuthRequirement.Required, cancellationToken);

        public Task<OperationOutcome> CreatePlaylistAsync(
            PlaylistWriteRequest request,
            CancellationToken cancellationToken) =>
            RunPlaylistCreationAsync(lease => playlists.CreateAsync(lease, request), cancellationToken);

        public Task<OperationOutcome> CreatePlaylistWithCoverAsync(
            string name,
            string? description,
            PlaylistVisibility visibility,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunPlaylistCreationAsync(
                lease => playlists.CreateWithCoverAsync(lease, name, description, visibility, picture, content),
                cancellationToken);

        public Task<OperationOutcome> ChangePlaylistAsync(
            Guid id,
            ChangePlaylistRequest request,
            CancellationToken cancellationToken) =>
            RunPlaylistChangeAsync(id, lease => playlists.ChangeAsync(lease, id, request), cancellationToken);

        public Task<OperationOutcome> ChangePlaylistWithCoverAsync(
            Guid id,
            ChangePlaylistRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunPlaylistChangeAsync(
                id,
                lease => playlists.ChangeWithCoverAsync(lease, id, request, picture, content),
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
            var collection = FindPlaylist(id);
            var refreshError = await playlists.DeleteAsync(lease, id);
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

            var collection = FindPlaylist(id);
            await api.CoAuthors.RemoveAsync(CoAuthorResource.Playlist, id, userId, lease.Token);
            lease.ThrowIfStale();
            var refresh = await store.RefreshPlaylistsAsync(lease);
            lease.ThrowIfStale();
            target.ApplyCurrentSnapshot();
            CloseCollection(collection);
            ReportRefreshFailure(refresh.Error);
        }, cancellationToken);

        public Task<OperationOutcome> AddTrackToPlaylistAsync(
            Guid playlistId,
            Guid trackId,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            PlaylistActionMessage = string.Empty;

            var playlist = FindPlaylist(playlistId)?.Playlist;
            if (playlist == null || !HasPlaylist(lease, playlistId))
                return;

            await playlists.AddTrackAsync(lease, playlistId, trackId);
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

            await playlists.RemoveTrackAsync(lease, playlistId, trackId);
            await RefreshPlaylistTracksAsync(playlistId, lease);
        }, cancellationToken);

        public Task<OperationOutcome> AddAlbumToPlaylistAsync(
            Guid albumId,
            Guid playlistId,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            AlbumActionMessage = string.Empty;

            var album = target.Albums.FirstOrDefault(p => p.Album?.Id == albumId)?.Album
                ?? throw new UserMessageException(UiText.AlbumNoLongerInLibrary);
            var playlist = target.Playlists.FirstOrDefault(p => p.Playlist?.Id == playlistId)?.Playlist
                ?? throw new UserMessageException(UiText.PlaylistNoLongerInLibrary);

            var count = await playlists.AddAlbumAsync(lease, playlistId, albumId);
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
            var trackIds = target.MyTracks
                .Where(track => track.IsAlbumTrackSelected)
                .Select(track => track.Id)
                .ToArray();
            var result = await albums.CreateWithCoverAsync(lease, title, description, year, picture, content, trackIds);
            if (result.OutcomeUnknown)
                throw result.Error ?? new UserMessageException(UiText.AlbumCreationUnconfirmed);

            target.Editor.Album.ClearSongSelection();

            if (result.Error != null)
            {
                await ShowIncompleteAlbumAsync(result.Album, lease);
                target.ApplyCurrentSnapshot();
                throw new UserMessageException(DescribeIncompleteAlbum(result.Error, result.RefreshError), result.Error);
            }

            target.Editor.FinishAlbumCreation();
            navigation.Navigate(NativeRoute.Albums, recordHistory: true);
            ReportRefreshFailure(result.RefreshError);
        }, cancellationToken);

        public Task<OperationOutcome> UploadTrackAsync(TrackUploadRequest request, CancellationToken cancellationToken) =>
            RunWriteAsync(async lease =>
            {
                var result = await tracks.UploadAsync(lease, request);
                ReportRefreshFailure(result.RefreshError);
            }, cancellationToken);

        public Task<OperationOutcome> ChangeTrackAsync(
            Guid id,
            ChangeTrackRequest request,
            CancellationToken cancellationToken) =>
            RunTrackChangeAsync(lease => tracks.ChangeAsync(lease, id, request), cancellationToken);

        public Task<OperationOutcome> ChangeTrackWithCoverAsync(
            Guid id,
            ChangeTrackRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunTrackChangeAsync(
                lease => tracks.ChangeWithCoverAsync(lease, id, request, picture, content),
                cancellationToken);

        public Task<OperationOutcome> DeleteMusicTrackAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            RunWriteAsync(async lease =>
            {
                if (track.Track.OwnerUserId == lease.UserId)
                    ReportRefreshFailure(await tracks.DeleteAsync(lease, track.Id));
            }, cancellationToken);

        async Task ShowIncompleteAlbumAsync(Album? album, SessionLease lease)
        {
            var collection = album == null ? null : target.Albums.FirstOrDefault(item => item.Album?.Id == album.Id);
            if (collection == null)
                navigation.Navigate(NativeRoute.Albums, recordHistory: true);
            else
                await target.OpenCollectionAsync(collection, lease);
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
            target.Editor.FinishPlaylistEdit();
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
            target.ApplyCurrentSnapshot();
            var item = target.Playlists.FirstOrDefault(p => p.Playlist?.Id == id);
            if (item == null)
            {
                store.UpsertPlaylistUnderLease(lease, result.Playlist);
                target.ApplyCurrentSnapshot();
                item = target.Playlists.First(p => p.Playlist?.Id == id);
            }

            await target.OpenCollectionAsync(item, lease);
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
            loading.RunAsync(async loadingToken =>
            {
                using var lease = session.Capture(AuthRequirement.Required, loadingToken);
                await ApplyWriteAsync(action, lease);
            }, cancellationToken);

        Task<OperationOutcome> RunWriteWithLeaseAsync(
            Func<SessionLease, Task> action,
            SessionLease lease,
            CancellationToken cancellationToken) =>
            loading.RunAsync(_ => ApplyWriteAsync(action, lease), cancellationToken);

        async Task ApplyWriteAsync(Func<SessionLease, Task> action, SessionLease lease)
        {
            lease.ThrowIfStale();
            if (!store.IsCurrentFor(lease))
                return;

            await action(lease);
            lease.ThrowIfStale();
            target.ApplyCurrentSnapshot();
        }

        async Task RefreshPlaylistTracksAsync(Guid playlistId, SessionLease lease)
        {
            var refresh = await store.RefreshPlaylistsAsync(lease);
            lease.ThrowIfStale();
            target.ApplyCurrentSnapshot();
            await target.RefreshSelectedPlaylistAsync(playlistId, lease);
            ReportRefreshFailure(refresh.Error);
        }

        CollectionViewModel? FindPlaylist(Guid id) =>
            target.Playlists.FirstOrDefault(item => item.Playlist?.Id == id);

        void CloseCollection(CollectionViewModel? collection)
        {
            if (collection != null)
                navigation.Forget(new CollectionTarget(collection));

            target.SelectCollection(null);
            navigation.Navigate(NativeRoute.Library, recordHistory: true);
        }

        void ReportRefreshFailure(Exception? error)
        {
            if (error != null)
                errors.Report(error);
        }

        bool HasPlaylist(SessionLease lease, Guid id) =>
            store.IsCurrentFor(lease)
            && store.Snapshot.Playlists.Any(item => item.Playlist.Id == id && item.Playlist.Role != ResourceRole.None);

        bool IsCoAuthor(Guid id) =>
            store.Snapshot.Playlists.Any(item => item.Playlist.Id == id && item.Playlist.Role == ResourceRole.CoAuthor);
    }
}
