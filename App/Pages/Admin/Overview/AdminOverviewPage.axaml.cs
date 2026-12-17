using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Musify.Native.Core.Pages.Admin.Overview;
using Musify.Native.Shared;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Pages.Admin.Overview
{
    public partial class AdminOverviewPage : View<AdminOverviewViewModel>
    {
        AdminOverviewViewModel? _observed;

        public AdminOverviewPage()
        {
            InitializeComponent();
            AttachedToVisualTree += (_, _) => Observe(ViewModel);
            DetachedFromVisualTree += (_, _) => Observe(null);
        }

        void Observe(AdminOverviewViewModel? viewModel)
        {
            if (ReferenceEquals(_observed, viewModel))
                return;

            if (_observed != null)
            {
                _observed.PropertyChanged -= OnViewModelPropertyChanged;
                _observed.Deactivate();
            }

            _observed = viewModel;
            if (viewModel == null)
                return;

            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            BuildStorage(viewModel.Storage);
            viewModel.Activate();
        }

        void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(AdminOverviewViewModel.Storage))
                BuildStorage(_observed?.Storage);
        }

        // The bar, its compact legend and the desktop cards are one entry per storage category.
        void BuildStorage(AdminStorageSummary? storage)
        {
            CapacitySegments.ColumnDefinitions.Clear();
            CapacitySegments.Children.Clear();
            CompactLegend.Children.Clear();
            StorageCards.Children.Clear();
            if (storage == null)
                return;

            var usedPercent = 0d;
            for (var index = 0; index < storage.Segments.Count; index++)
            {
                var segment = storage.Segments[index];
                usedPercent += segment.PercentOfCapacity;

                CapacitySegments.ColumnDefinitions.Add(new ColumnDefinition(segment.PercentOfCapacity, GridUnitType.Star));
                var bar = new Border { Classes = { "admin-storage-segment" } };
                SetCategoryClasses(bar, segment);
                Grid.SetColumn(bar, index);
                CapacitySegments.Children.Add(bar);

                var legend = new StackPanel { Spacing = 2 };
                legend.Children.Add(CreateName(segment, segment.CompactLabel, fontSize: 12));
                legend.Children.Add(new TextBlock
                {
                    Text = segment.SizeLabel,
                    FontSize = 16,
                    LineHeight = 20,
                    FontWeight = FontWeight.SemiBold
                });
                Grid.SetColumn(legend, index);
                CompactLegend.Children.Add(legend);

                var card = new Border { Classes = { "admin-metric" } };
                ViewportClasses.SetIsTracked(card, true);
                var content = new StackPanel();
                content.Children.Add(CreateName(segment, segment.Label, fontSize: 16));
                var size = new TextBlock { Text = segment.SizeLabel, Classes = { "admin-metric-value" } };
                ViewportClasses.SetIsTracked(size, true);
                content.Children.Add(size);
                card.Child = content;
                Grid.SetColumn(card, index);
                StorageCards.Children.Add(card);
            }

            // The free space keeps the remaining width of the bar empty.
            CapacitySegments.ColumnDefinitions.Add(new ColumnDefinition(Math.Max(0, 100 - usedPercent), GridUnitType.Star));
        }

        static StackPanel CreateName(AdminStorageSegment segment, string label, double fontSize)
        {
            var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var dot = new Ellipse { Classes = { "admin-storage-dot" } };
            SetCategoryClasses(dot, segment);
            name.Children.Add(dot);
            name.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = fontSize,
                LineHeight = 20,
                Classes = { "admin-storage-name" }
            });
            return name;
        }

        static void SetCategoryClasses(Control control, AdminStorageSegment segment)
        {
            control.Classes.Set("images", segment.IsImages);
            control.Classes.Set("metadata", segment.IsMetadata);
        }
    }
}
