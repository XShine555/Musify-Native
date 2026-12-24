using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Musify.Native.Core.Pages.Albums;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared;
using Musify.Native.Shared.Components.Tracks;

namespace Musify.Native.Pages.Albums
{
    public partial class AlbumsPage : View<AlbumsViewModel>
    {
        readonly ActionMenu _actions;

        public AlbumsPage()
        {
            _actions = new ActionMenu(this);
            InitializeComponent();
            DetachedFromVisualTree += (_, _) => _actions.Close();
        }

        void OnAlbumCardClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is not Button card || card.DataContext is not CollectionViewModel collection || ViewModel == null)
                return;

            var album = collection.Album;
            if (album == null)
                return;

            _actions.Show(card, collection.Title, ViewModel.BuildActions(album));
        }

        void OnAlbumCardKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key != Key.Apps
                && (eventArgs.Key != Key.F10 || !eventArgs.KeyModifiers.HasFlag(KeyModifiers.Shift)))
                return;

            eventArgs.Handled = true;
            OnAlbumCardClicked(sender, new RoutedEventArgs());
        }

        void OnAlbumCardContextRequested(object? sender, ContextRequestedEventArgs eventArgs)
        {
            if (sender is not Button)
                return;

            eventArgs.Handled = true;
            OnAlbumCardClicked(sender, new RoutedEventArgs());
        }
    }
}
