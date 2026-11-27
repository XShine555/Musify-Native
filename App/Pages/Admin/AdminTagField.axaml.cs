using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Musify.Native.Shared.Components;

namespace Musify.Native.Pages.Admin
{
    public partial class AdminTagField : UserControl
    {
        public static readonly StyledProperty<string> LabelProperty =
            AvaloniaProperty.Register<AdminTagField, string>(nameof(Label), string.Empty);

        public static readonly StyledProperty<IReadOnlyList<string>?> TagsProperty =
            AvaloniaProperty.Register<AdminTagField, IReadOnlyList<string>?>(nameof(Tags));

        public static readonly StyledProperty<string> AddLabelProperty =
            AvaloniaProperty.Register<AdminTagField, string>(nameof(AddLabel), string.Empty);

        public static readonly StyledProperty<string> AddUnavailableReasonProperty =
            AvaloniaProperty.Register<AdminTagField, string>(nameof(AddUnavailableReason), string.Empty);

        public static readonly StyledProperty<bool> ShowsGenreNamesProperty =
            AvaloniaProperty.Register<AdminTagField, bool>(nameof(ShowsGenreNames));

        public AdminTagField() => InitializeComponent();

        public string Label
        {
            get => GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        public IReadOnlyList<string>? Tags
        {
            get => GetValue(TagsProperty);
            set => SetValue(TagsProperty, value);
        }

        public string AddLabel
        {
            get => GetValue(AddLabelProperty);
            set => SetValue(AddLabelProperty, value);
        }

        public string AddUnavailableReason
        {
            get => GetValue(AddUnavailableReasonProperty);
            set => SetValue(AddUnavailableReasonProperty, value);
        }

        public bool ShowsGenreNames
        {
            get => GetValue(ShowsGenreNamesProperty);
            set => SetValue(ShowsGenreNamesProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == LabelProperty)
                LabelText.Text = Label;
            else if (change.Property == AddLabelProperty)
                AutomationProperties.SetName(AddButton, AddLabel);
            else if (change.Property == AddUnavailableReasonProperty)
                ToolTip.SetTip(AddButton, AddUnavailableReason);
            else if (change.Property == TagsProperty || change.Property == ShowsGenreNamesProperty)
                UpdateTags();
        }

        void UpdateTags()
        {
            foreach (var pill in TagsPanel.Children.Where(child => child != AddButton).ToArray())
                TagsPanel.Children.Remove(pill);

            var index = 0;
            foreach (var tag in Tags ?? [])
            {
                var text = ShowsGenreNames ? GenrePicker.DisplayName(tag) : tag;
                TagsPanel.Children.Insert(index++, new Border
                {
                    Classes = { "admin-tag" },
                    Child = new TextBlock { Text = text }
                });
            }
        }
    }
}
