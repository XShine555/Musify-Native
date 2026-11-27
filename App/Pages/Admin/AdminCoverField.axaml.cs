using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Musify.Native.Core.Api;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Services;

namespace Musify.Native.Pages.Admin
{
    public partial class AdminCoverField : UserControl
    {
        public static readonly StyledProperty<CoverSource?> CoverProperty =
            AvaloniaProperty.Register<AdminCoverField, CoverSource?>(nameof(Cover));

        public static readonly StyledProperty<string> CoverKindProperty =
            AvaloniaProperty.Register<AdminCoverField, string>(nameof(CoverKind), "Song");

        Bitmap? _preview;

        CancellationTokenSource? _pickerCancellation;

        public AdminCoverField()
        {
            InitializeComponent();
            DetachedFromVisualTree += (_, _) =>
            {
                _pickerCancellation?.Cancel();
                CoverPreview.Source = null;
                _preview?.Dispose();
                _preview = null;
            };
        }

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

        public IFilePickerService? FilePickerService { get; set; }

        public ImagePickerPurpose Purpose { get; set; } = ImagePickerPurpose.TrackCover;

        public BackgroundWork? BackgroundTasks { get; set; }

        void OnChooseCoverClicked(object? sender, RoutedEventArgs eventArgs) =>
            BackgroundTasks?.Run(_ => ChooseCoverAsync(), nameof(OnChooseCoverClicked));

        async Task ChooseCoverAsync()
        {
            var filePicker = FilePickerService;
            if (filePicker == null)
                return;

            _pickerCancellation?.Cancel();
            using var pickerCancellation = new CancellationTokenSource();
            _pickerCancellation = pickerCancellation;
            try
            {
                var selectedAsset = await filePicker.PickImageAsync(Purpose, pickerCancellation.Token);
                if (selectedAsset == null || pickerCancellation.IsCancellationRequested)
                    return;

                var preview = await CoverPreviewLoader.LoadAsync(selectedAsset, pickerCancellation.Token);
                if (pickerCancellation.IsCancellationRequested || TopLevel.GetTopLevel(this) == null)
                {
                    preview.Dispose();
                    return;
                }

                CoverPreview.Source = preview;
                _preview?.Dispose();
                _preview = preview;
                CurrentCover.IsVisible = false;
                CoverPlaceholder.IsVisible = false;
                CoverError.IsVisible = false;
            }
            catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested)
            {
                // The editor was closed while the picker was open.
            }
            catch (Exception exception)
            {
                CoverError.Text = UiText.UnableToOpenSelectedCoverImagePrefix + exception.Message;
                CoverError.IsVisible = true;
            }
            finally
            {
                if (ReferenceEquals(_pickerCancellation, pickerCancellation))
                    _pickerCancellation = null;
            }
        }
    }
}
