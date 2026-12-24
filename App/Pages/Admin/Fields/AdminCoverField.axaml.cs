using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Services.Artwork;

namespace Musify.Native.Pages.Admin.Fields
{
    public partial class AdminCoverField : UserControl, ICoverPickerTarget
    {
        public static readonly StyledProperty<CoverSource?> CoverProperty =
            AvaloniaProperty.Register<AdminCoverField, CoverSource?>(nameof(Cover));

        public static readonly StyledProperty<IconKind> CoverKindProperty =
            AvaloniaProperty.Register<AdminCoverField, IconKind>(nameof(CoverKind), IconKind.Song);

        CoverPicker? _picker;

        public AdminCoverField()
        {
            InitializeComponent();
            DetachedFromVisualTree += (_, _) => _picker?.Clear();
        }

        public CoverSource? Cover
        {
            get => GetValue(CoverProperty);
            set => SetValue(CoverProperty, value);
        }

        public IconKind CoverKind
        {
            get => GetValue(CoverKindProperty);
            set => SetValue(CoverKindProperty, value);
        }

        public void EnableSelection(
            IFilePickerService filePicker,
            BackgroundWork background,
            IErrorReporter errors,
            ImagePickerPurpose purpose) =>
            _picker = CoverPicker.Create(this, filePicker, background, errors, purpose);

        void ICoverPickerTarget.ShowCover(PickedCover cover)
        {
            CoverPreview.Source = cover.Preview;
            CurrentCover.IsVisible = false;
            CoverPlaceholder.IsVisible = false;
            CoverError.IsVisible = false;
        }

        void ICoverPickerTarget.ClearCover() => CoverPreview.Source = null;

        void ICoverPickerTarget.ShowCoverError(string message)
        {
            CoverError.Text = message;
            CoverError.IsVisible = true;
        }

        void OnChooseCoverClicked(object? sender, RoutedEventArgs eventArgs) => _picker?.Choose();
    }
}
