using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Musify.Native.Core.Pages.Player;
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

            if (session.List.DataContext is not NowPlayingViewModel viewModel)
                return;

            var targetIndex = FindTargetIndex(session, viewModel.Queue.Upcoming, offsetY);
            if (targetIndex < 0 || targetIndex == viewModel.Queue.Upcoming.IndexOf(session.Track))
                return;

            var request = new UpcomingMoveRequest(session.Track, targetIndex);
            if (viewModel.Queue.MoveUpcomingCommand.CanExecute(request))
                viewModel.Queue.MoveUpcomingCommand.Execute(request);
        }

        static int FindTargetIndex(DragSession session, IList<TrackViewModel> tracks, double offsetY)
        {
            var draggedIndex = tracks.IndexOf(session.Track);
            var draggedCenterY = session.Row.Bounds.Center.Y + offsetY;
            var otherRows = session.List.GetRealizedContainers()
                .Where(row => row != session.Row && row.DataContext is TrackViewModel)
                .OrderBy(row => row.Bounds.Y)
                .ToList();

            var previousRow = otherRows.LastOrDefault(row => row.Bounds.Center.Y < draggedCenterY);
            if (previousRow?.DataContext is TrackViewModel previousTrack)
            {
                var previousIndex = tracks.IndexOf(previousTrack);
                return previousIndex < draggedIndex ? previousIndex + 1 : previousIndex;
            }

            return otherRows.FirstOrDefault()?.DataContext is TrackViewModel nextTrack
                ? Math.Min(tracks.IndexOf(nextTrack), draggedIndex)
                : -1;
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
