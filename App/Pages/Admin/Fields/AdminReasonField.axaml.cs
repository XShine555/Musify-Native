using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Musify.Native.Core.Localization;

namespace Musify.Native.Pages.Admin.Fields
{
    public partial class AdminReasonField : UserControl
    {
        public static readonly StyledProperty<string> ReasonProperty =
            AvaloniaProperty.Register<AdminReasonField, string>(
                nameof(Reason),
                string.Empty,
                defaultBindingMode: BindingMode.TwoWay);

        public static readonly StyledProperty<string> PlaceholderProperty =
            AvaloniaProperty.Register<AdminReasonField, string>(nameof(Placeholder), string.Empty);

        public static readonly StyledProperty<string> LabelProperty =
            AvaloniaProperty.Register<AdminReasonField, string>(nameof(Label), UiText.ReasonForChange);

        public AdminReasonField() => InitializeComponent();

        public string Reason
        {
            get => GetValue(ReasonProperty);
            set => SetValue(ReasonProperty, value);
        }

        public string Placeholder
        {
            get => GetValue(PlaceholderProperty);
            set => SetValue(PlaceholderProperty, value);
        }

        public string Label
        {
            get => GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }
    }
}
