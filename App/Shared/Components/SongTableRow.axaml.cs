using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components
{
    public partial class SongTableRow : UserControl
    {
        public static readonly StyledProperty<ICommand?> RemoveCommandProperty =
            AvaloniaProperty.Register<SongTableRow, ICommand?>(nameof(RemoveCommand));

        public static readonly StyledProperty<object?> RemoveCommandParameterProperty =
            AvaloniaProperty.Register<SongTableRow, object?>(nameof(RemoveCommandParameter));

        public static readonly StyledProperty<string> RemoveLabelProperty =
            AvaloniaProperty.Register<SongTableRow, string>(nameof(RemoveLabel), "Remove");

        public static readonly StyledProperty<string> RemoveIconProperty =
            AvaloniaProperty.Register<SongTableRow, string>(nameof(RemoveIcon), "Close");

        public static readonly StyledProperty<bool> IsRemoveVisibleProperty =
            AvaloniaProperty.Register<SongTableRow, bool>(nameof(IsRemoveVisible), true);

        public static readonly StyledProperty<bool> IsCompactProperty =
            AvaloniaProperty.Register<SongTableRow, bool>(nameof(IsCompact));

        public SongTableRow()
        {
            InitializeComponent();
            Classes.CollectionChanged += (_, _) => IsCompact = Classes.Contains(ViewPortClasses.CompactClass);
            ApplyLayout();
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

        public bool IsCompact
        {
            get => GetValue(IsCompactProperty);
            set => SetValue(IsCompactProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == IsCompactProperty)
                ApplyLayout();
            else if (change.Property == RemoveIconProperty && RemoveIconControl != null)
                RemoveIconControl.Kind = RemoveIcon;
        }

        void ApplyLayout()
        {
            if (RowGrid == null)
                return;

            var columns = RowGrid.ColumnDefinitions;
            columns[0].Width = IsCompact ? new GridLength(0) : new GridLength(4, GridUnitType.Star);
            columns[1].Width = IsCompact ? new GridLength(1, GridUnitType.Star) : new GridLength(36, GridUnitType.Star);
            columns[2].Width = IsCompact ? new GridLength(0) : new GridLength(38, GridUnitType.Star);
            columns[3].Width = IsCompact ? new GridLength(0) : new GridLength(11.5, GridUnitType.Star);
            columns[4].Width = IsCompact ? new GridLength(0) : new GridLength(10.5, GridUnitType.Star);

            NumberText.IsVisible = AlbumText.IsVisible = DurationText.IsVisible = !IsCompact;
            TitleButton.Margin = IsCompact ? new Thickness(0) : new Thickness(16, 0);
            RowGrid.Classes.Set("compact", IsCompact);
        }
    }
}
