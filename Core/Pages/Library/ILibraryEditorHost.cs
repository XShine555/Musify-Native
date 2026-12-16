using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    // What the editors need from the library they edit.
    public interface ILibraryEditorHost
    {
        bool IsLoading { get; }

        void SelectCollection(CollectionViewModel? collection);

        bool CanEditPlaylist(CollectionViewModel collection);

        void ResetAlbumCreation();
    }
}
