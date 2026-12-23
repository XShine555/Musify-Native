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

        public void ClearAlbumActionMessage() => AlbumActionMessage = string.Empty;

        public void ResetAlbumCreation() => albums.ResetCreationBlock();

        public SessionLease CaptureWriteLease(CancellationToken cancellationToken) =>
            session.Capture(AuthRequirement.Required, cancellationToken);

        public Task CreatePlaylistAsync(PlaylistWriteRequest request, CancellationToken cancellationToken) =>
            RunPlaylistCreationAsync(lease => playlists.CreateAsync(lease, request), cancellationToken);

        public Task CreatePlaylistWithCoverAsync(
            string name,
            string? description,
            PlaylistVisibility visibility,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunPlaylistCreationAsync(
                lease => playlists.CreateWithCoverAsync(lease, name, description, visibility, picture, content),
                cancellationToken);

        public Task ChangePlaylistAsync(
            Guid id,
            ChangePlaylistRequest request,
            CancellationToken cancellationToken) =>
            RunPlaylistChangeAsync(id, lease => playlists.ChangeAsync(lease, id, request), cancellationToken);

        public Task ChangePlaylistWithCoverAsync(
            Guid id,
            ChangePlaylistRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunPlaylistChangeAsync(
                id,
                lease => playlists.ChangeWithCoverAsync(lease, id, request, picture, content),
                cancellationToken);

        public async Task DeletePlaylistAsync(Guid id, CancellationToken cancellationToken)
        {
            using var lease = CaptureWriteLease(cancellationToken);
            await DeletePlaylistAsync(id, lease);
        }

        public Task DeletePlaylistAsync(Guid id, SessionLease lease) => RunWriteWithLeaseAsync(async _ =>
        {
            if (!HasPlaylist(lease, id) || IsCoAuthor(id))
                return;

            lease.ThrowIfStale();
            await playlists.DeleteAsync(lease, id);
            lease.ThrowIfStale();

            target.SelectCollection(null);
            navigation.Navigate(NativeRoute.Library, recordHistory: true);
        }, lease, lease.Token);

        public Task LeavePlaylistAsync(Guid id, CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            var userId = lease.UserId;
            if (userId == null || !HasPlaylist(lease, id) || !IsCoAuthor(id))
                return;

            await api.CoAuthors.RemoveAsync(CoAuthorResource.Playlist, id, userId, lease.Token);
            lease.ThrowIfStale();
            var refresh = await store.RefreshPlaylistsAsync(lease);
            lease.ThrowIfStale();
            target.SelectCollection(null);
            target.ApplyCurrentSnapshot();
            navigation.Navigate(NativeRoute.Library, recordHistory: true);
            if (refresh.Error != null)
                errors.Report(refresh.Error);
        }, cancellationToken);

        public Task AddTrackToPlaylistAsync(
            Guid playlistId,
            Guid trackId,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            if (!HasPlaylist(lease, playlistId))
                return;

            await playlists.AddTrackAsync(lease, playlistId, trackId);
            await target.OpenCollectionAsync(target.Playlists.FirstOrDefault(p => p.Playlist?.Id == playlistId), lease);
        }, cancellationToken);

        public Task RemoveTrackFromPlaylistAsync(
            Guid playlistId,
            Guid trackId,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            if (!HasPlaylist(lease, playlistId))
                return;

            await playlists.RemoveTrackAsync(lease, playlistId, trackId);
            await target.OpenCollectionAsync(target.Playlists.FirstOrDefault(p => p.Playlist?.Id == playlistId), lease);
        }, cancellationToken);

        public Task AddAlbumToPlaylistAsync(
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

        public Task CreateAlbumWithCoverAsync(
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
            {
                errors.Report(result.Error ?? new UserMessageException(UiText.AlbumCreationUnconfirmed));
                return;
            }

            target.Editor.Album.ClearSongSelection();

            if (result.Error != null)
            {
                await ShowIncompleteAlbumAsync(result.Album, lease);
                errors.Report(new UserMessageException(DescribeIncompleteAlbum(result.Error, result.RefreshError), result.Error));
                return;
            }

            target.Editor.FinishAlbumCreation();
            navigation.Navigate(NativeRoute.Albums, recordHistory: true);
            if (result.RefreshError != null)
                errors.Report(result.RefreshError);
        }, cancellationToken);

        public Task UploadTrackAsync(TrackUploadRequest request, CancellationToken cancellationToken) =>
            RunWriteAsync(lease => tracks.UploadAsync(lease, request), cancellationToken);

        public Task ChangeTrackAsync(Guid id, ChangeTrackRequest request, CancellationToken cancellationToken) =>
            RunTrackChangeAsync(lease => tracks.ChangeAsync(lease, id, request), cancellationToken);

        public Task ChangeTrackWithCoverAsync(
            Guid id,
            ChangeTrackRequest request,
            PictureUploadRequest picture,
            Stream content,
            CancellationToken cancellationToken) =>
            RunTrackChangeAsync(
                lease => tracks.ChangeWithCoverAsync(lease, id, request, picture, content),
                cancellationToken);

        public Task DeleteMusicTrackAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            RunWriteAsync(async lease =>
            {
                if (track.Track.OwnerUserId == lease.UserId)
                    await tracks.DeleteAsync(lease, track.Id);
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

        Task RunPlaylistCreationAsync(
            Func<SessionLease, Task<PlaylistWriteResult>> create,
            CancellationToken cancellationToken) => RunWriteAsync(async lease =>
        {
            var result = await create(lease);
            target.Editor.FinishPlaylistEdit();
            if (result.RefreshError != null)
                errors.Report(result.RefreshError);
        }, cancellationToken);

        Task RunPlaylistChangeAsync(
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
            if (result.RefreshError != null)
                errors.Report(result.RefreshError);
        }, cancellationToken);

        Task RunTrackChangeAsync(Func<SessionLease, Task<Track>> change, CancellationToken cancellationToken) =>
            RunWriteAsync(async lease =>
            {
                var track = await change(lease);
                TrackChanged?.Invoke(track);
            }, cancellationToken);

        Task RunWriteAsync(Func<SessionLease, Task> action, CancellationToken cancellationToken) =>
            loading.RunAsync(async loadingToken =>
            {
                using var lease = session.Capture(AuthRequirement.Required, loadingToken);
                await ApplyWriteAsync(action, lease);
            }, cancellationToken);

        Task RunWriteWithLeaseAsync(Func<SessionLease, Task> action, SessionLease lease, CancellationToken cancellationToken) =>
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

        bool HasPlaylist(SessionLease lease, Guid id) =>
            store.IsCurrentFor(lease)
            && store.Snapshot.Playlists.Any(item => item.Playlist.Id == id && item.Playlist.Role != ResourceRole.None);

        bool IsCoAuthor(Guid id) =>
            store.Snapshot.Playlists.Any(item => item.Playlist.Id == id && item.Playlist.Role == ResourceRole.CoAuthor);
    }
}
