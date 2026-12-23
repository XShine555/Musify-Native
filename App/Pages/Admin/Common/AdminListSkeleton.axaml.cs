using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace Musify.Native.Pages.Admin.Common
{
    public partial class AdminListSkeleton : UserControl
    {
        public static readonly StyledProperty<bool> IsActiveProperty =
            AvaloniaProperty.Register<AdminListSkeleton, bool>(nameof(IsActive));

        public static readonly StyledProperty<IReadOnlyList<int>> RowsProperty =
            AvaloniaProperty.Register<AdminListSkeleton, IReadOnlyList<int>>(nameof(Rows), []);

        public static readonly StyledProperty<IDataTemplate?> WideRowProperty =
            AvaloniaProperty.Register<AdminListSkeleton, IDataTemplate?>(nameof(WideRow));

        public static readonly StyledProperty<IDataTemplate?> CompactRowProperty =
            AvaloniaProperty.Register<AdminListSkeleton, IDataTemplate?>(nameof(CompactRow));

        public AdminListSkeleton()
        {
            IsVisible = false;
            InitializeComponent();
        }

        public bool IsActive
        {
            get => GetValue(IsActiveProperty);
            set => SetValue(IsActiveProperty, value);
        }

        public IReadOnlyList<int> Rows
        {
            get => GetValue(RowsProperty);
            set => SetValue(RowsProperty, value);
        }

        public IDataTemplate? WideRow
        {
            get => GetValue(WideRowProperty);
            set => SetValue(WideRowProperty, value);
        }

        public IDataTemplate? CompactRow
        {
            get => GetValue(CompactRowProperty);
            set => SetValue(CompactRowProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == IsActiveProperty)
                IsVisible = IsActive;
        }
    }
}
