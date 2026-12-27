using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;

namespace Musify.Native.Shared.Behaviors
{
    /// <summary>
    /// The picture of the row that follows the pointer and the line where it would land. They are drawn over the window,
    /// so the rows never move while the list scrolls.
    /// </summary>
    sealed class QueueDragVisuals
    {
        const double GhostOpacity = 0.8;

        const double LineThickness = 2;

        readonly ItemsControl _list;

        readonly OverlayLayer? _overlay;

        readonly Image _ghost;

        readonly Border _line = new Border
        {
            Classes = { "queue-drop-line" },
            Height = LineThickness,
            IsHitTestVisible = false,
            IsVisible = false
        };

        readonly Point _grabPoint;

        public QueueDragVisuals(ItemsControl list, ContentPresenter row, Point pressedAt)
        {
            _list = list;
            _overlay = OverlayLayer.GetOverlayLayer(list);
            _grabPoint = TopLevel.GetTopLevel(row)?.TranslatePoint(pressedAt, row) ?? default;
            _ghost = new Image
            {
                Source = Draw(row),
                Width = row.Bounds.Width,
                Height = row.Bounds.Height,
                Opacity = GhostOpacity,
                IsHitTestVisible = false
            };
            _overlay?.Children.Add(_line);
            _overlay?.Children.Add(_ghost);
        }

        static RenderTargetBitmap Draw(ContentPresenter row)
        {
            var scaling = TopLevel.GetTopLevel(row)?.RenderScaling ?? 1;
            var bitmap = new RenderTargetBitmap(
                PixelSize.FromSize(row.Bounds.Size, scaling),
                new Vector(96 * scaling, 96 * scaling));
            bitmap.Render(row);

            return bitmap;
        }

        public void MoveGhost(PointerEventArgs eventArgs)
        {
            if (_overlay == null)
                return;

            var position = eventArgs.GetPosition(_overlay) - _grabPoint;
            Canvas.SetLeft(_ghost, position.X);
            Canvas.SetTop(_ghost, position.Y);
        }

        public void ShowLine(Control row, bool isAfter, ScrollViewer? viewport)
        {
            // The rows end with the space between songs: the line goes in the middle of it.
            var content = row.GetVisualChildren().FirstOrDefault();
            var halfGap = content == null ? 0 : (row.Bounds.Height - content.Bounds.Bottom) / 2;
            var lineY = (isAfter ? row.Bounds.Bottom : row.Bounds.Top) - halfGap;
            var position = _overlay == null ? null : _list.TranslatePoint(new Point(0, lineY), _overlay);
            var viewportTop = _overlay == null ? null : viewport?.TranslatePoint(default, _overlay);
            var isInView = viewportTop == null
                || (position?.Y >= viewportTop.Value.Y && position?.Y <= viewportTop.Value.Y + viewport!.Bounds.Height);

            _line.IsVisible = position.HasValue && isInView;
            if (!position.HasValue)
                return;

            _line.Width = _list.Bounds.Width;
            Canvas.SetLeft(_line, position.Value.X);
            Canvas.SetTop(_line, position.Value.Y - (LineThickness / 2));
        }

        public void HideLine() => _line.IsVisible = false;

        public void Remove()
        {
            _overlay?.Children.Remove(_line);
            _overlay?.Children.Remove(_ghost);
            (_ghost.Source as RenderTargetBitmap)?.Dispose();
            _ghost.Source = null;
        }
    }
}
