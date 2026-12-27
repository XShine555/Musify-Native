using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Pages.Queue;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Shared.Behaviors
{
    /// <summary>
    /// One drag of a queue row, from the press to the drop. The list keeps the pointer, because scrolling reuses the row
    /// that started the drag.
    /// </summary>
    sealed class QueueDrag
    {
        const double DraggedRowOpacity = 0.4;

        const double ScrollEdge = 48;

        const double MaximumScrollStep = 14;

        static readonly TimeSpan _scrollInterval = TimeSpan.FromMilliseconds(16);

        readonly ItemsControl _list;

        readonly TrackViewModel _track;

        readonly QueueViewModel _queue;

        readonly ScrollViewer? _scrollViewer;

        readonly QueueDragVisuals _visuals;

        readonly DispatcherTimer _scrollTimer;

        Point _pointerInScroll;

        int _targetIndex = -1;

        QueueDrag(ItemsControl list, ContentPresenter row, TrackViewModel track, QueueViewModel queue, Point pressedAt)
        {
            _list = list;
            _track = track;
            _queue = queue;
            _scrollViewer = list.FindAncestorOfType<ScrollViewer>();
            _visuals = new QueueDragVisuals(list, row, pressedAt);
            _scrollTimer = new DispatcherTimer(_scrollInterval, DispatcherPriority.Input, OnScrollTick);
        }

        /// <param name="pressedAt">Where the pointer went down, in the window.</param>
        public static bool TryStart(Control source, PointerEventArgs eventArgs, Point pressedAt)
        {
            var list = source.FindAncestorOfType<ItemsControl>();
            var row = source.FindAncestorOfType<ContentPresenter>();
            if (list?.DataContext is not NowPlayingViewModel viewModel
                || row == null
                || source.DataContext is not TrackViewModel track
                || track.QueueEntryId == null)
                return false;

            new QueueDrag(list, row, track, viewModel.Queue, pressedAt).Start(eventArgs);

            return true;
        }

        void Start(PointerEventArgs eventArgs)
        {
            _list.PointerMoved += OnMoved;
            _list.PointerReleased += OnReleased;
            _list.PointerCaptureLost += OnCaptureLost;
            eventArgs.Pointer.Capture(_list);
            Follow(eventArgs);
            _scrollTimer.Start();
        }

        void OnMoved(object? sender, PointerEventArgs eventArgs)
        {
            Follow(eventArgs);
            eventArgs.Handled = true;
        }

        void OnReleased(object? sender, PointerReleasedEventArgs eventArgs)
        {
            Follow(eventArgs);
            var targetIndex = _targetIndex;
            Finish();
            eventArgs.Pointer.Capture(null);
            eventArgs.Handled = true;

            if (targetIndex < 0)
                return;

            var request = new UpcomingMoveRequest(_track, targetIndex);
            if (_queue.MoveUpcomingCommand.CanExecute(request))
                _queue.MoveUpcomingCommand.Execute(request);
        }

        void OnCaptureLost(object? sender, PointerCaptureLostEventArgs eventArgs) => Finish();

        void OnScrollTick(object? sender, EventArgs eventArgs)
        {
            if (_scrollViewer == null)
                return;

            var distanceToTop = _pointerInScroll.Y;
            var distanceToBottom = _scrollViewer.Bounds.Height - _pointerInScroll.Y;
            var step = GetScrollStep(distanceToBottom) - GetScrollStep(distanceToTop);
            if (step == 0)
                return;

            _scrollViewer.Offset = _scrollViewer.Offset.WithY(_scrollViewer.Offset.Y + step);
            // The rows under a still pointer are other ones now.
            _scrollViewer.UpdateLayout();
            UpdateTarget();
        }

        static double GetScrollStep(double distanceToEdge) =>
            MaximumScrollStep * Math.Clamp((ScrollEdge - distanceToEdge) / ScrollEdge, 0, 1);

        void Follow(PointerEventArgs eventArgs)
        {
            _pointerInScroll = eventArgs.GetPosition(_scrollViewer ?? (Visual)_list);
            _visuals.MoveGhost(eventArgs);
            UpdateTarget();
        }

        void UpdateTarget()
        {
            var pointerY = _scrollViewer == null
                ? _pointerInScroll.Y
                : _scrollViewer.TranslatePoint(_pointerInScroll, _list)?.Y ?? 0;
            var rows = _list.GetRealizedContainers().Where(row => row.DataContext is TrackViewModel).ToList();
            foreach (var row in rows)
                row.Opacity = row.DataContext == _track ? DraggedRowOpacity : 1;

            var nearestRow = rows.MinBy(row => GetDistance(row, pointerY));
            var isAfter = nearestRow != null && pointerY > nearestRow.Bounds.Center.Y;
            _targetIndex = FindTargetIndex(nearestRow, isAfter);

            // No line where dropping would leave the order as it is.
            if (nearestRow == null || _targetIndex < 0)
                _visuals.HideLine();
            else
                _visuals.ShowLine(nearestRow, isAfter, _scrollViewer);
        }

        static double GetDistance(Control row, double pointerY) =>
            Math.Max(0, Math.Max(row.Bounds.Top - pointerY, pointerY - row.Bounds.Bottom));

        int FindTargetIndex(Control? overRow, bool isAfter)
        {
            var draggedIndex = _queue.Upcoming.IndexOf(_track);
            var overIndex = overRow?.DataContext is TrackViewModel track ? _queue.Upcoming.IndexOf(track) : -1;
            if (draggedIndex < 0 || overIndex < 0)
                return -1;

            var insertionIndex = isAfter ? overIndex + 1 : overIndex;
            var targetIndex = insertionIndex > draggedIndex ? insertionIndex - 1 : insertionIndex;

            return targetIndex == draggedIndex ? -1 : targetIndex;
        }

        void Finish()
        {
            _scrollTimer.Stop();
            _list.PointerMoved -= OnMoved;
            _list.PointerReleased -= OnReleased;
            _list.PointerCaptureLost -= OnCaptureLost;
            _visuals.Remove();

            foreach (var row in _list.GetRealizedContainers())
                row.Opacity = 1;
        }
    }
}
