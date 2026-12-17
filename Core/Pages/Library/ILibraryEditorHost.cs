using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public interface ILibraryEditorHost
    {
        bool IsLoading { get; }

        void SelectCollection(CollectionViewModel? collection);

        bool CanEditPlaylist(CollectionViewModel collection);

        void ResetAlbumCreation();
    }
}
