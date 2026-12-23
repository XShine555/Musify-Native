using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components.Tracks
{
    public partial class SongTableRow : UserControl
    {
        public static readonly StyledProperty<ICommand?> RemoveCommandProperty =
            AvaloniaProperty.Register<SongTableRow, ICommand?>(nameof(RemoveCommand));

        public static readonly StyledProperty<object?> RemoveCommandParameterProperty =
            AvaloniaProperty.Register<SongTableRow, object?>(nameof(RemoveCommandParameter));

        public static readonly StyledProperty<string> RemoveLabelProperty =
            AvaloniaProperty.Register<SongTableRow, string>(nameof(RemoveLabel), UiText.Remove);

        public static readonly StyledProperty<string> RemoveIconProperty =
            AvaloniaProperty.Register<SongTableRow, string>(nameof(RemoveIcon), "ClosePlain");

        public static readonly StyledProperty<bool> IsRemoveVisibleProperty =
            AvaloniaProperty.Register<SongTableRow, bool>(nameof(IsRemoveVisible), true);

        public SongTableRow()
        {
            InitializeComponent();
            RowGrid.AddHandler(PointerPressedEvent, OnRowPointerPressed, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
            RowGrid.AddHandler(PointerReleasedEvent, OnRowPointerEnded, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
            RowGrid.PointerCaptureLost += OnRowPointerEnded;
            RowGrid.PointerExited += OnRowPointerEnded;
            RowGrid.Tapped += OnRowTapped;
        }

        void OnRowPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (e.Source is Visual source && IsInsideAction(source, includeTitle: false))
                return;
            RowGrid.Classes.Set("row-pressed", true);
        }

        void OnRowPointerEnded(object? sender, RoutedEventArgs e) => RowGrid.Classes.Set("row-pressed", false);

        // The whole card is the hit target; the title button and remove button keep their own behavior.
        void OnRowTapped(object? sender, TappedEventArgs e)
        {
            if (HoldGesture.IsReleaseSuppressed)
                return;
            if (e.Source is Visual source && IsInsideAction(source, includeTitle: true))
                return;
            if (DataContext is TrackViewModel { PlayCommand: { } play } && play.CanExecute(null))
                play.Execute(null);
        }

        bool IsInsideAction(Visual source, bool includeTitle)
        {
            for (Visual? current = source; current != null && !ReferenceEquals(current, RowGrid); current = current.GetVisualParent())
                if (current is Button button && (includeTitle || !ReferenceEquals(button, TitleButton)))
                    return true;
            return false;
        }

        public ICommand? RemoveCommand
        {
            get => GetValue(RemoveCommandProperty);
            set => SetValue(RemoveCommandProperty, value);
        }

        public object? RemoveCommandParameter
        {
            get => GetValue(RemoveCommandParameterProperty);
            set => SetValue(RemoveCommandParameterProperty, value);
        }

        public string RemoveLabel
        {
            get => GetValue(RemoveLabelProperty);
            set => SetValue(RemoveLabelProperty, value);
        }

        public string RemoveIcon
        {
            get => GetValue(RemoveIconProperty);
            set => SetValue(RemoveIconProperty, value);
        }

        public bool IsRemoveVisible
        {
            get => GetValue(IsRemoveVisibleProperty);
            set => SetValue(IsRemoveVisibleProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == RemoveIconProperty && RemoveIconControl != null)
                RemoveIconControl.Kind = RemoveIcon;
        }
    }
}
