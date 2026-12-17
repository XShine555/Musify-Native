using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Musify.Native.Core.Api;

namespace Musify.Native.Pages.Admin.Fields
{
    // Shows the cover of an administration editor and the image chosen for it. Choosing is the dialog's job: this
    // control only asks for it.
    public partial class AdminCoverField : UserControl
    {
        public static readonly StyledProperty<CoverSource?> CoverProperty =
            AvaloniaProperty.Register<AdminCoverField, CoverSource?>(nameof(Cover));

        public static readonly StyledProperty<string> CoverKindProperty =
            AvaloniaProperty.Register<AdminCoverField, string>(nameof(CoverKind), "Song");

        Bitmap? _preview;

        public AdminCoverField()
        {
            InitializeComponent();
            DetachedFromVisualTree += (_, _) =>
            {
                CoverPreview.Source = null;
                _preview?.Dispose();
                _preview = null;
            };
        }

        public event Action? ChooseRequested;

        // The cover the item has now, shown until another image is chosen.
        public CoverSource? Cover
        {
            get => GetValue(CoverProperty);
            set => SetValue(CoverProperty, value);
        }

        public string CoverKind
        {
            get => GetValue(CoverKindProperty);
            set => SetValue(CoverKindProperty, value);
        }

        // Takes ownership of the preview.
        public void ShowPreview(Bitmap preview)
        {
            CoverPreview.Source = preview;
            _preview?.Dispose();
            _preview = preview;
            CurrentCover.IsVisible = false;
            CoverPlaceholder.IsVisible = false;
            CoverError.IsVisible = false;
        }

        public void ShowError(string message)
        {
            CoverError.Text = message;
            CoverError.IsVisible = true;
        }

        void OnChooseCoverClicked(object? sender, RoutedEventArgs eventArgs) => ChooseRequested?.Invoke();
    }
}
