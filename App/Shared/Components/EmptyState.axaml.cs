using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components
{
    public partial class EmptyState : UserControl
    {
        public static readonly StyledProperty<string> TitleProperty =
            AvaloniaProperty.Register<EmptyState, string>(nameof(Title), string.Empty);

        public static readonly StyledProperty<double> TitleFontSizeProperty =
            AvaloniaProperty.Register<EmptyState, double>(nameof(TitleFontSize), 22);

        public static readonly StyledProperty<double> GapProperty =
            AvaloniaProperty.Register<EmptyState, double>(nameof(Gap), 20);

        public static readonly StyledProperty<double> ActionHeightProperty =
            AvaloniaProperty.Register<EmptyState, double>(nameof(ActionHeight), 40);

        public static readonly StyledProperty<Avalonia.Layout.HorizontalAlignment> ActionAlignmentProperty =
            AvaloniaProperty.Register<EmptyState, Avalonia.Layout.HorizontalAlignment>(
                nameof(ActionAlignment),
                Avalonia.Layout.HorizontalAlignment.Center);

        public static readonly StyledProperty<string> DescriptionProperty =
            AvaloniaProperty.Register<EmptyState, string>(nameof(Description), string.Empty);

        public static readonly StyledProperty<string> IconKindProperty =
            AvaloniaProperty.Register<EmptyState, string>(nameof(IconKind), "Search");

        public static readonly StyledProperty<string> ActionLabelProperty =
            AvaloniaProperty.Register<EmptyState, string>(nameof(ActionLabel), string.Empty);

        public static readonly StyledProperty<ICommand?> ActionCommandProperty =
            AvaloniaProperty.Register<EmptyState, ICommand?>(nameof(ActionCommand));

        public static readonly StyledProperty<string> ActionSizeProperty =
            AvaloniaProperty.Register<EmptyState, string>(nameof(ActionSize), "Default");

        public static readonly StyledProperty<bool> CenteredProperty =
            AvaloniaProperty.Register<EmptyState, bool>(nameof(Centered));

        public static readonly StyledProperty<bool> ContentSizedProperty =
            AvaloniaProperty.Register<EmptyState, bool>(nameof(ContentSized));

        public static readonly StyledProperty<string> BadgeToneProperty =
            AvaloniaProperty.Register<EmptyState, string>(nameof(BadgeTone), "Surface");

        public EmptyState()
        {
            InitializeComponent();
            UpdateVisualProperties();
        }

        public string Title
        {
            get => GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public double TitleFontSize
        {
            get => GetValue(TitleFontSizeProperty);
            set => SetValue(TitleFontSizeProperty, value);
        }

        public double Gap
        {
            get => GetValue(GapProperty);
            set => SetValue(GapProperty, value);
        }

        public double ActionHeight
        {
            get => GetValue(ActionHeightProperty);
            set => SetValue(ActionHeightProperty, value);
        }

        public Avalonia.Layout.HorizontalAlignment ActionAlignment
        {
            get => GetValue(ActionAlignmentProperty);
            set => SetValue(ActionAlignmentProperty, value);
        }

        public string Description
        {
            get => GetValue(DescriptionProperty);
            set => SetValue(DescriptionProperty, value);
        }

        public string IconKind
        {
            get => GetValue(IconKindProperty);
            set => SetValue(IconKindProperty, value);
        }

        public string ActionLabel
        {
            get => GetValue(ActionLabelProperty);
            set => SetValue(ActionLabelProperty, value);
        }

        public ICommand? ActionCommand
        {
            get => GetValue(ActionCommandProperty);
            set => SetValue(ActionCommandProperty, value);
        }

        public string ActionSize
        {
            get => GetValue(ActionSizeProperty);
            set => SetValue(ActionSizeProperty, value);
        }

        public bool Centered
        {
            get => GetValue(CenteredProperty);
            set => SetValue(CenteredProperty, value);
        }

        public bool ContentSized
        {
            get => GetValue(ContentSizedProperty);
            set => SetValue(ContentSizedProperty, value);
        }

        public string BadgeTone
        {
            get => GetValue(BadgeToneProperty);
            set => SetValue(BadgeToneProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == TitleProperty
                || change.Property == DescriptionProperty
                || change.Property == IconKindProperty
                || change.Property == ActionLabelProperty
                || change.Property == ActionCommandProperty
                || change.Property == ActionSizeProperty
                || change.Property == CenteredProperty
                || change.Property == ContentSizedProperty
                || change.Property == BadgeToneProperty)
            {
                UpdateVisualProperties();
            }
        }

        void UpdateVisualProperties()
        {
            if (IconBadge == null || ActionButton == null)
                return;

            IconBadge.Classes.Remove("raised");
            IconBadge.Classes.Remove("on-raised");
            IconBadge.Classes.Remove("elevated");
            var tone = BadgeTone.Trim().ToLowerInvariant();
            if (tone == "raised" || tone == "on-raised" || tone == "elevated")
                IconBadge.Classes.Add(tone);

            EmptyLayout.Classes.Remove("centered");
            EmptyLayout.Classes.Remove("content-sized");
            if (Centered)
                EmptyLayout.Classes.Add("centered");
            if (ContentSized)
                EmptyLayout.Classes.Add("content-sized");

            foreach (var size in new[] { "small", "medium", "large", "compact" })
                ActionButton.Classes.Remove($"size-{size}");
            var actionSize = ActionSize.Trim().ToLowerInvariant();
            if (actionSize == "small" || actionSize == "medium" || actionSize == "large" || actionSize == "compact")
                ActionButton.Classes.Add($"size-{actionSize}");

            IconBadge.IsVisible = !string.IsNullOrWhiteSpace(IconKind);
            ActionButton.IsVisible = !string.IsNullOrWhiteSpace(ActionLabel);
        }
    }
}
