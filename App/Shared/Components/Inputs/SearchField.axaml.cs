using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace Musify.Native.Shared.Components.Inputs
{
    public sealed partial class SearchField : UserControl
    {
        public static readonly StyledProperty<string?> TextProperty =
            AvaloniaProperty.Register<SearchField, string?>(
                nameof(Text),
                string.Empty,
                defaultBindingMode: BindingMode.TwoWay);

        public static readonly StyledProperty<string> PlaceholderProperty =
            AvaloniaProperty.Register<SearchField, string>(nameof(Placeholder), string.Empty);

        public SearchField()
        {
            InitializeComponent();
        }

        public string? Text
        {
            get => GetValue(TextProperty);
            set => SetValue(TextProperty, value);
        }

        public string Placeholder
        {
            get => GetValue(PlaceholderProperty);
            set => SetValue(PlaceholderProperty, value);
        }

        public TextBox TextBox => Input;
    }
}
