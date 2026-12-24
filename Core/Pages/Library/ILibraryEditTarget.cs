using System.Collections.ObjectModel;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public interface ILibraryEditTarget
    {
        LibraryEditorViewModel Editor { get; }

        BatchedObservableCollection<TrackViewModel> MyTracks { get; }

        ObservableCollection<CollectionViewModel> Playlists { get; }

        ObservableCollection<CollectionViewModel> Albums { get; }

        void SelectCollection(CollectionViewModel? collection);

        void ApplyCurrentSnapshot();

        Task RefreshSelectedPlaylistAsync(Guid playlistId, SessionLease lease);

        Task OpenCollectionAsync(CollectionViewModel? collection, SessionLease lease);
    }
}
