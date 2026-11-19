using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components
{
    public partial class PageHeader : UserControl
    {
        public static readonly StyledProperty<string> TitleProperty =
            AvaloniaProperty.Register<PageHeader, string>(nameof(Title), string.Empty);

        public static readonly StyledProperty<string> SubtitleProperty =
            AvaloniaProperty.Register<PageHeader, string>(nameof(Subtitle), string.Empty);

        public PageHeader()
        {
            InitializeComponent();
            UpdateText();
        }

        public string Title
        {
            get => GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public string Subtitle
        {
            get => GetValue(SubtitleProperty);
            set => SetValue(SubtitleProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == TitleProperty || change.Property == SubtitleProperty)
            {
                UpdateText();
            }
        }

        void UpdateText()
        {
            if (TitleText == null || SubtitleText == null)
            {
                return;
            }

            TitleText.Text = Title;
            SubtitleText.Text = Subtitle;
        }
    }
}
