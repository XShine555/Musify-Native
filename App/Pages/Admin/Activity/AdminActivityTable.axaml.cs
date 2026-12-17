using System.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Musify.Native.Core.Localization;

namespace Musify.Native.Pages.Admin.Activity
{
    // The WebApp AdminActivityTable: the overview shows recent changes, the activity log adds each reason.
    public partial class AdminActivityTable : UserControl
    {
        public static readonly StyledProperty<IEnumerable?> EntriesProperty =
            AvaloniaProperty.Register<AdminActivityTable, IEnumerable?>(nameof(Entries));

        public static readonly StyledProperty<bool> ShowReasonProperty =
            AvaloniaProperty.Register<AdminActivityTable, bool>(nameof(ShowReason));

        public static readonly StyledProperty<bool> AreRowsHiddenProperty =
            AvaloniaProperty.Register<AdminActivityTable, bool>(nameof(AreRowsHidden));

        public AdminActivityTable()
        {
            InitializeComponent();
            UpdateColumns();
        }

        public IEnumerable? Entries
        {
            get => GetValue(EntriesProperty);
            set => SetValue(EntriesProperty, value);
        }

        // Hides the rows and keeps the header while a skeleton stands in for them.
        public bool AreRowsHidden
        {
            get => GetValue(AreRowsHiddenProperty);
            set => SetValue(AreRowsHiddenProperty, value);
        }

        public bool ShowReason
        {
            get => GetValue(ShowReasonProperty);
            set => SetValue(ShowReasonProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == EntriesProperty)
            {
                WideRows.ItemsSource = Entries;
                CompactRows.ItemsSource = Entries;
            }
            else if (change.Property == AreRowsHiddenProperty)
            {
                WideRows.IsVisible = !AreRowsHidden;
                // A viewport style owns the visibility of the compact rows, so their host is hidden instead.
                CompactHost.IsVisible = !AreRowsHidden;
            }
            else if (change.Property == ShowReasonProperty)
            {
                UpdateColumns();
            }
        }

        void UpdateColumns()
        {
            if (Resources[ShowReason ? "LogRow" : "OverviewRow"] is IDataTemplate template)
                WideRows.ItemTemplate = template;

            CompactRows.Classes.Set("with-reason", ShowReason);

            HeaderColumn[] columns = ShowReason
                ? [
                    new HeaderColumn(UiText.Change, 17.5),
                    new HeaderColumn(UiText.Resource, 17.5),
                    new HeaderColumn(UiText.Actor, 15),
                    new HeaderColumn(UiText.Reason, 25),
                    new HeaderColumn(UiText.Date, 25)
                ]
                : [
                    new HeaderColumn(UiText.Change, 28),
                    new HeaderColumn(UiText.Resource, 25),
                    new HeaderColumn(UiText.Actor, 22),
                    new HeaderColumn(UiText.Date, 25)
                ];
            WideHeader.ColumnDefinitions.Clear();
            WideHeader.Children.Clear();
            for (var index = 0; index < columns.Length; index++)
            {
                WideHeader.ColumnDefinitions.Add(new ColumnDefinition(columns[index].Weight, GridUnitType.Star));
                var heading = new TextBlock { Text = columns[index].Label, Classes = { "admin-heading" } };
                Grid.SetColumn(heading, index);
                WideHeader.Children.Add(heading);
            }
        }

        sealed record HeaderColumn(string Label, double Weight);
    }
}
