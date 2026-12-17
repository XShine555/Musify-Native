using System.Globalization;
using System.Text;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Admin.Editing;
using Musify.Native.Shared.Components.Icons;

namespace Musify.Native.Pages.Admin.Fields
{
    // The WebApp AdminTagField: pills, a remove button on the ones the administrator can take off, and an add button
    // that is unavailable because administrators cannot add contributors.
    public partial class AdminTagField : UserControl
    {
        static readonly CompositeFormat _remove = CompositeFormat.Parse(UiText.RemoveTagFormat);

        public static readonly StyledProperty<string> LabelProperty =
            AvaloniaProperty.Register<AdminTagField, string>(nameof(Label), string.Empty);

        public static readonly StyledProperty<IReadOnlyList<AdminTag>?> TagsProperty =
            AvaloniaProperty.Register<AdminTagField, IReadOnlyList<AdminTag>?>(nameof(Tags));

        public static readonly StyledProperty<ICommand?> RemoveCommandProperty =
            AvaloniaProperty.Register<AdminTagField, ICommand?>(nameof(RemoveCommand));

        public static readonly StyledProperty<string> AddLabelProperty =
            AvaloniaProperty.Register<AdminTagField, string>(nameof(AddLabel), string.Empty);

        public static readonly StyledProperty<string> AddUnavailableReasonProperty =
            AvaloniaProperty.Register<AdminTagField, string>(nameof(AddUnavailableReason), string.Empty);

        // Replaces the unavailable add button where adding is possible.
        public static readonly StyledProperty<Control?> AddControlProperty =
            AvaloniaProperty.Register<AdminTagField, Control?>(nameof(AddControl));

        public AdminTagField() => InitializeComponent();

        public Control? AddControl
        {
            get => GetValue(AddControlProperty);
            set => SetValue(AddControlProperty, value);
        }

        public string Label
        {
            get => GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        public IReadOnlyList<AdminTag>? Tags
        {
            get => GetValue(TagsProperty);
            set => SetValue(TagsProperty, value);
        }

        // Receives the key of the removed tag.
        public ICommand? RemoveCommand
        {
            get => GetValue(RemoveCommandProperty);
            set => SetValue(RemoveCommandProperty, value);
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

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == LabelProperty)
                LabelText.Text = Label;
            else if (change.Property == AddLabelProperty)
            {
                AddButton.Content = AddLabel;
                AutomationProperties.SetName(AddButton, AddLabel);
            }
            else if (change.Property == AddControlProperty && AddControl != null)
            {
                AddButton.IsVisible = false;
                TagsPanel.Children.Add(AddControl);
            }
            else if (change.Property == AddUnavailableReasonProperty)
                ToolTip.SetTip(AddButton, AddUnavailableReason);
            else if (change.Property == TagsProperty || change.Property == RemoveCommandProperty)
                UpdateTags();
        }

        void UpdateTags()
        {
            foreach (var pill in TagsPanel.Children.Where(child => child != AddButton && child != AddControl).ToArray())
                TagsPanel.Children.Remove(pill);

            var index = 0;
            foreach (var tag in Tags ?? [])
                TagsPanel.Children.Insert(index++, CreatePill(tag));
        }

        Border CreatePill(AdminTag tag)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            content.Children.Add(new TextBlock { Text = tag.Label, VerticalAlignment = VerticalAlignment.Center });
            if (tag.IsRemovable)
            {
                var remove = new Button
                {
                    Classes = { "admin-tag-remove" },
                    Command = RemoveCommand,
                    CommandParameter = tag.Key,
                    Content = new MusifyIcon { Kind = "ClosePlain", Size = 14 }
                };
                AutomationProperties.SetName(remove, string.Format(CultureInfo.InvariantCulture, _remove, tag.Label));
                content.Children.Add(remove);
            }

            var pill = new Border { Classes = { "admin-tag" }, Child = content };
            pill.Classes.Set("removable", tag.IsRemovable);

            return pill;
        }
    }
}
