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

        const double CompactRowHeight = 64;

        const double DesktopRowHeight = 72;

        // The web compact number column is 28 px plus the 12 px row padding and the 12 px gap that follows it.
        const double CompactNumberColumnWidth = 52;

        const double CompactCoverSize = 32;

        const double DesktopCoverSize = 48;

        static readonly Thickness _tableCellInset = new Thickness(16, 0);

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

        // Up to 1024 px the web lists each song as a 64 px raised item: number, 32 px cover, title and artist, and
        // duration, without the album column. The remove action keeps its zero-width column, as before.
        void ApplyLayout()
        {
            if (RowGrid == null)
                return;

            var columns = RowGrid.ColumnDefinitions;
            columns[0].Width = IsCompact ? new GridLength(CompactNumberColumnWidth) : new GridLength(4, GridUnitType.Star);
            columns[1].Width = IsCompact ? new GridLength(1, GridUnitType.Star) : new GridLength(36, GridUnitType.Star);
            columns[2].Width = IsCompact ? new GridLength(0) : new GridLength(38, GridUnitType.Star);
            columns[3].Width = IsCompact ? GridLength.Auto : new GridLength(11.5, GridUnitType.Star);
            columns[4].Width = IsCompact ? new GridLength(0) : new GridLength(10.5, GridUnitType.Star);

            AlbumText.IsVisible = !IsCompact;
            RowGrid.Height = IsCompact ? CompactRowHeight : DesktopRowHeight;
            NumberText.FontSize = IsCompact ? 14 : 13;
            DurationText.FontSize = IsCompact ? 14 : 13;
            DurationText.Margin = IsCompact ? new Thickness(12, 0) : _tableCellInset;
            TitleButton.Margin = IsCompact ? new Thickness(0) : new Thickness(16, 0);
            IdentityGrid.ColumnDefinitions[0].Width = new GridLength(IsCompact ? CompactCoverSize : DesktopCoverSize);
            IdentityGrid.ColumnSpacing = IsCompact ? 12 : 16;
            CoverFrame.Width = CoverFrame.Height = CoverArt.Width = CoverArt.Height =
                IsCompact ? CompactCoverSize : DesktopCoverSize;
            ArtistText.FontSize = IsCompact ? 12 : 13;
            ArtistText.LineHeight = IsCompact ? 18 : 17;
            RowGrid.Classes.Set("compact", IsCompact);
        }
    }
}
