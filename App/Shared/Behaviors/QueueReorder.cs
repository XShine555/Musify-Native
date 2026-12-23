using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Musify.Native.Core.Pages.Queue;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Shared.Behaviors
{
    public static class QueueReorder
    {
        const int DraggedZIndex = 10;

        public static readonly AttachedProperty<bool> IsHandleProperty =
            AvaloniaProperty.RegisterAttached<Control, Control, bool>("IsHandle");

        static DragSession? _session;

        static QueueReorder()
        {
            IsHandleProperty.Changed.AddClassHandler<Control>(OnIsHandleChanged);
        }

        public static bool GetIsHandle(Control control) => control.GetValue(IsHandleProperty);

        public static void SetIsHandle(Control control, bool value) => control.SetValue(IsHandleProperty, value);

        static void OnIsHandleChanged(Control handle, AvaloniaPropertyChangedEventArgs change)
        {
            handle.PointerPressed -= OnPressed;
            handle.PointerMoved -= OnMoved;
            handle.PointerReleased -= OnReleased;
            handle.PointerCaptureLost -= OnCaptureLost;

            if (!change.GetNewValue<bool>())
                return;

            handle.PointerPressed += OnPressed;
            handle.PointerMoved += OnMoved;
            handle.PointerReleased += OnReleased;
            handle.PointerCaptureLost += OnCaptureLost;
        }

        static void OnPressed(object? sender, PointerPressedEventArgs eventArgs)
        {
            if (sender is not Control handle || handle.DataContext is not TrackViewModel track)
                return;

            var list = handle.FindAncestorOfType<ItemsControl>();
            var row = handle.FindAncestorOfType<ContentPresenter>();
            if (list == null || row == null || row.Bounds.Height <= 0)
                return;

            _session = new DragSession(list, row, track, eventArgs.GetPosition(list).Y);
            row.ZIndex = DraggedZIndex;
            eventArgs.Pointer.Capture(handle);
            eventArgs.Handled = true;
        }

        static void OnMoved(object? sender, PointerEventArgs eventArgs)
        {
            var session = _session;
            if (session == null)
                return;

            var offsetY = eventArgs.GetPosition(session.List).Y - session.StartY;
            session.Row.RenderTransform = new TranslateTransform(0, offsetY);
            eventArgs.Handled = true;
        }

        static void OnReleased(object? sender, PointerReleasedEventArgs eventArgs)
        {
            var session = _session;
            if (session == null)
                return;

            var offsetY = eventArgs.GetPosition(session.List).Y - session.StartY;
            Finish(session);
            eventArgs.Pointer.Capture(null);
            eventArgs.Handled = true;

            if (session.List.DataContext is not MusifyViewModel viewModel)
                return;

            var steps = (int)Math.Round(offsetY / session.Row.Bounds.Height);
            if (steps == 0)
                return;

            var items = viewModel.Queue.Upcoming;
            var request = new UpcomingMoveRequest(session.Track, items.IndexOf(session.Track) + steps);
            if (viewModel.Queue.MoveUpcomingCommand.CanExecute(request))
                viewModel.Queue.MoveUpcomingCommand.Execute(request);
        }

        static void OnCaptureLost(object? sender, PointerCaptureLostEventArgs eventArgs)
        {
            if (_session != null)
                Finish(_session);
        }

        static void Finish(DragSession session)
        {
            session.Row.RenderTransform = null;
            session.Row.ZIndex = 0;
            _session = null;
        }

        sealed record DragSession(ItemsControl List, ContentPresenter Row, TrackViewModel Track, double StartY);
    }
}
