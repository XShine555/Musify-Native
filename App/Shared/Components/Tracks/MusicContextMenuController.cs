using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Shared.Components.Tracks
{
    public sealed class MusicContextMenuController : IDisposable
    {
        readonly Control _host;

        readonly MusicMenuViewModel _menu;

        readonly IDialogService _dialogService;

        readonly ActionMenu _actions;

        bool _disposed;

        public MusicContextMenuController(Control host, MusicMenuViewModel menu, IDialogService dialogService)
        {
            _host = host;
            _menu = menu;
            _dialogService = dialogService;
            _actions = new ActionMenu(host);
            host.AddHandler(Control.ContextRequestedEvent, OnContextRequested);
            host.AddHandler(InputElement.HoldingEvent, OnHolding);
            host.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel, true);
            host.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel, true);
        }

        static void OnPointerPressed(object? sender, PointerPressedEventArgs eventArgs) => HoldGesture.Clear();

        static void OnPointerReleased(object? sender, PointerReleasedEventArgs eventArgs)
        {
            if (HoldGesture.IsReleaseSuppressed)
                eventArgs.Handled = true;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _host.RemoveHandler(Control.ContextRequestedEvent, OnContextRequested);
            _host.RemoveHandler(InputElement.HoldingEvent, OnHolding);
            _host.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);
            _host.RemoveHandler(InputElement.PointerReleasedEvent, OnPointerReleased);
            _actions.Close();
        }

        void OnContextRequested(object? sender, ContextRequestedEventArgs eventArgs)
        {
            if (_disposed || eventArgs.Handled || eventArgs.Source is not Visual source)
                return;

            if (ShowMenu(source))
                eventArgs.Handled = true;
        }

        void OnHolding(object? sender, HoldingRoutedEventArgs eventArgs)
        {
            if (_disposed || eventArgs.Handled || eventArgs.HoldingState != HoldingState.Started
                || eventArgs.PointerType != PointerType.Touch || eventArgs.Source is not Visual source)
                return;

            if (_actions.IsOpen)
                return;

            if (ShowMenu(source))
            {
                HoldGesture.SuppressRelease();
                eventArgs.Handled = true;
            }
        }

        bool ShowMenu(Visual source)
        {
            var target = ResolveTarget(source);
            if (target == null)
                return false;

            if (ViewportClasses.IsPhone(source) && OptionSheet.IsAnyOpen)
                return true;

            _actions.Show(target.Anchor, target.Title, target.Actions);

            return true;
        }

        MenuTarget? ResolveTarget(Visual source)
        {
            for (Visual? visual = source; visual != null; visual = visual.GetVisualParent())
            {
                if (visual is not Control control)
                    continue;

                if (control.DataContext is TrackViewModel track)
                    return new MenuTarget(control, track.Title, _menu.BuildTrackActions(track));

                if (control.DataContext is CollectionViewModel collection && !collection.IsAlbum)
                    return new MenuTarget(
                        control,
                        collection.Title,
                        _menu.BuildCollectionActions(collection, _dialogService));
            }

            return null;
        }

        sealed record MenuTarget(Control Anchor, string Title, IReadOnlyList<MenuAction> Actions);
    }
}
