using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Musify.Native.Core.Localization;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components.PlayBack
{
    public sealed class QueueDragHandle : Border
    {
        const int LineCount = 3;

        const double LineSpacing = 3;

        public QueueDragHandle()
        {
            Classes.Add("queue-drag-handle");
            QueueReorder.SetIsHandle(this, value: true);
            AutomationProperties.SetName(this, UiText.ReorderQueueEntry);
            Child = CreateLines();
        }

        protected override Type StyleKeyOverride => typeof(Border);

        static StackPanel CreateLines()
        {
            var lines = new StackPanel
            {
                Spacing = LineSpacing,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            for (var line = 0; line < LineCount; line++)
                lines.Children.Add(new Border { Classes = { "queue-drag-line" } });

            return lines;
        }
    }
}
