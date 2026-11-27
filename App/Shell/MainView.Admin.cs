using System.ComponentModel;
using Avalonia.Controls;
using Musify.Native.Core.Pages.Admin;
using Musify.Native.Pages.Admin;

namespace Musify.Native.Shell
{
    public partial class MainView
    {
        // Administration editors and their modals cover the whole window, like the WebApp dialogs and the song editor.
        void AttachAdminEditors()
        {
            foreach (var list in AdminDeletionHosts())
            {
                list.PropertyChanged += OnAdminEditorChanged;
                list.Action.PropertyChanged += OnAdminActionChanged;
            }
        }

        void DetachAdminEditors()
        {
            foreach (var list in AdminDeletionHosts())
            {
                list.PropertyChanged -= OnAdminEditorChanged;
                list.Action.PropertyChanged -= OnAdminActionChanged;
            }
        }

        IEnumerable<IAdminDeletionHost> AdminDeletionHosts()
        {
            var admin = _viewModel.Admin;
            return [admin.Songs, admin.Playlists, admin.Albums];
        }

        void OnAdminEditorChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(AdminSongsViewModel.Editor))
                ShowAdminEditor();
            else if (eventArgs.PropertyName == nameof(AdminSongsViewModel.Deletion))
                ShowAdminModal();
        }

        void OnAdminActionChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(AdminActionState.HasFailed))
                ShowAdminModal();
        }

        void ShowAdminEditor()
        {
            var admin = _viewModel.Admin;
            Control? dialog = null;
            if (admin.Songs.Editor != null)
                dialog = new AdminSongEditorDialog(_shellServices.FilePickerService, _viewModel.Background) { DataContext = admin.Songs };
            else if (admin.Playlists.Editor != null)
                dialog = new AdminPlaylistEditorDialog(_shellServices.FilePickerService, _viewModel.Background) { DataContext = admin.Playlists };
            else if (admin.Albums.Editor != null)
                dialog = new AdminAlbumEditorDialog(_shellServices.FilePickerService, _viewModel.Background) { DataContext = admin.Albums };

            if (dialog == null && AdminEditorHost.Content == null)
                return;

            AdminEditorHost.Content = dialog;
            AdminEditorHost.IsVisible = dialog != null;
            UpdateAdminDialogBackground();
        }

        // A failure modal goes over the deletion confirmation or the editor that started the action.
        void ShowAdminModal()
        {
            Control? modal = null;
            foreach (var list in AdminDeletionHosts())
            {
                if (list.Action.HasFailed)
                {
                    modal = new AdminFailureModal { DataContext = list.Action };
                    break;
                }

                if (list.Deletion != null)
                    modal = new AdminDeleteConfirmation { DataContext = list };
            }

            if (modal == null && AdminModalHost.Content == null)
                return;

            AdminModalHost.Content = modal;
            AdminModalHost.IsVisible = modal != null;
            UpdateAdminDialogBackground();
        }

        void UpdateAdminDialogBackground() =>
            SetDialogBackgroundState(isOpen: AdminEditorHost.Content != null || AdminModalHost.Content != null);
    }
}
