using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Musify.Native.Shared.Components.Navigation
{
    public partial class PageHeader : UserControl
    {
        // DM Sans OS/2 sCapHeight (700 of 1000 units per em). Avalonia's font metrics do not expose the cap height.
        const double CapHeightPerEm = 0.7;

        const string HasTextClass = "has-text";

        const string HasActionsClass = "has-actions";

        public static readonly StyledProperty<string> TitleProperty =
            AvaloniaProperty.Register<PageHeader, string>(nameof(Title), string.Empty);

        public static readonly StyledProperty<string> DescriptionProperty =
            AvaloniaProperty.Register<PageHeader, string>(nameof(Description), string.Empty);

        public static readonly StyledProperty<string?> CompactDescriptionProperty =
            AvaloniaProperty.Register<PageHeader, string?>(nameof(CompactDescription));

        public static readonly StyledProperty<object?> ActionsProperty =
            AvaloniaProperty.Register<PageHeader, object?>(nameof(Actions));

        public PageHeader()
        {
            InitializeComponent();
            TitleText.PropertyChanged += OnTitleTextPropertyChanged;
            UpdateText();
            UpdateActions();
            UpdateTitleCapTrim();
        }

        public string Title
        {
            get => GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public string Description
        {
            get => GetValue(DescriptionProperty);
            set => SetValue(DescriptionProperty, value);
        }

        // Shown up to 1024 px instead of Description. When it is not set, the compact layout shows Description.
        public string? CompactDescription
        {
            get => GetValue(CompactDescriptionProperty);
            set => SetValue(CompactDescriptionProperty, value);
        }

        public object? Actions
        {
            get => GetValue(ActionsProperty);
            set => SetValue(ActionsProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == TitleProperty
                || change.Property == DescriptionProperty
                || change.Property == CompactDescriptionProperty)
            {
                UpdateText();
            }
            else if (change.Property == ActionsProperty)
            {
                UpdateActions();
            }
        }

        void UpdateText()
        {
            if (TitleText == null || DescriptionText == null || CompactDescriptionText == null)
                return;

            var compactDescription = CompactDescription ?? Description;

            TitleText.Text = Title;
            DescriptionText.Text = Description;
            DescriptionText.Classes.Set(HasTextClass, !string.IsNullOrEmpty(Description));
            CompactDescriptionText.Text = compactDescription;
            CompactDescriptionText.Classes.Set(HasTextClass, !string.IsNullOrEmpty(compactDescription));
        }

        void UpdateActions()
        {
            if (ActionsPresenter == null || HeaderLayout == null)
                return;

            if (ActionsPresenter.Content is Control previous)
                previous.PropertyChanged -= OnActionsPropertyChanged;

            ActionsPresenter.Content = Actions;

            if (Actions is Control actions)
                actions.PropertyChanged += OnActionsPropertyChanged;

            UpdateHasActions();
        }

        // An actions control hidden by its own binding takes no room, as an empty WebApp actions snippet.
        void OnActionsPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.Property == IsVisibleProperty)
                UpdateHasActions();
        }

        void UpdateHasActions()
        {
            var hasActions = Actions is Control actions ? actions.IsVisible : Actions != null;
            HeaderLayout.Classes.Set(HasActionsClass, hasActions);
        }

        void OnTitleTextPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.Property == TextBlock.FontSizeProperty
                || eventArgs.Property == TextBlock.LineHeightProperty
                || eventArgs.Property == TextBlock.FontWeightProperty
                || eventArgs.Property == TextBlock.FontFamilyProperty)
            {
                UpdateTitleCapTrim();
            }
        }

        // WebApp trims the title's line box down to the cap height (text-box: trim-start cap alphabetic), so the
        // header's top spacing is measured from the top of the capital letters. Avalonia has no equivalent, so the
        // space between the line box top and the cap top is removed with a negative top margin.
        void UpdateTitleCapTrim()
        {
            var typeface = new Typeface(TitleText.FontFamily, TitleText.FontStyle, TitleText.FontWeight);
            using var layout = new TextLayout(
                "H",
                typeface,
                TitleText.FontSize,
                Brushes.Transparent,
                lineHeight: TitleText.LineHeight,
                letterSpacing: TitleText.LetterSpacing);
            var baseline = layout.TextLines[0].Baseline;
            var capTop = baseline - (CapHeightPerEm * TitleText.FontSize);

            TitleText.Margin = new Thickness(0, -Math.Max(0, capTop), 0, 0);
        }
    }
}
