using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Services;
using Musify.Native.Shared;
using Musify.Native.Shared.Components;

namespace Musify.Native.Pages.Editors
{
    public partial class UploadPage : View<UploadViewModel>
    {
        readonly IFilePickerService _filePicker;

        readonly BackgroundWork _background;

        readonly IErrorReporter _errors;

        Bitmap? _editorPreview;

        readonly Dictionary<UploadDraftViewModel, Bitmap> _previews = [];

        bool _detached;

        // Rows are prepared after every layout pass of the window, so they are only walked again after a row was
        // created or a draft changed its status.
        bool _isRowsStale = true;

        int _preparedRowsSignature;

        CancellationTokenSource? _filePickerCancellation;

        public event Action? EditorVisibilityChanged;

        public bool IsEditorOpen => ViewModel?.Editor.IsOpen == true;

        public bool HasDialog => ViewModel?.HasDialog == true;

        public bool HasFiles => ViewModel?.Batch.HasDrafts == true;

        public UploadBatchViewModel? Batch => ViewModel?.Batch;

        public UploadPage(IFilePickerService filePicker, BackgroundWork background, IErrorReporter errors)
        {
            _filePicker = filePicker;
            _background = background;
            _errors = errors;
            InitializeComponent();
            UploadEmpty.ActionCommand = new RelayCommand(() => OnChooseAudioClicked(this, new RoutedEventArgs()));
            RemoveConfirmation.ConfirmCommand = new RelayCommand(OnRemoveConfirmed);
            DataContextChanged += (_, _) => AttachViewModel();
            DraftItems.ContainerPrepared += (_, _) => _isRowsStale = true;
            DraftItems.LayoutUpdated += (_, _) => PrepareChangedRows();

            EditorGenres.SelectionChanged += (_, _) =>
            {
                var viewModel = ViewModel;
                if (viewModel != null)
                    viewModel.Editor.Tags = EditorGenres.SelectedGenres;
            };

            AttachedToVisualTree += (_, _) => _background.Run(
                token => PrepareAttachedPageAsync(token),
                "Prepare upload page");

            DetachedFromVisualTree += (_, _) =>
            {
                _detached = true;
                _filePickerCancellation?.Cancel();

                _editorPreview?.Dispose();
                _editorPreview = null;

                foreach (var preview in _previews.Values)
                    preview.Dispose();
                _previews.Clear();
            };
        }

        public Control TakeDialogLayer()
        {
            if (UploadDialogs.Parent is Panel parent)
                parent.Children.Remove(UploadDialogs);

            UploadDialogs.DataContext = ViewModel;
            return UploadDialogs;
        }

        void AttachViewModel()
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            _isRowsStale = true;

            viewModel.Batch.PropertyChanged += (_, _) => EditorVisibilityChanged?.Invoke();
            viewModel.Editor.Closed += OnEditorClosed;
            viewModel.PropertyChanged += (_, eventArgs) =>
            {
                if (eventArgs.PropertyName == nameof(UploadViewModel.HasDialog))
                    EditorVisibilityChanged?.Invoke();
            };
            EditorVisibilityChanged?.Invoke();
        }

        void OnEditorClosed()
        {
            _filePickerCancellation?.Cancel();
            EditorCoverPreview.Source = null;
            _editorPreview?.Dispose();
            _editorPreview = null;

            EditorVisibilityChanged?.Invoke();
        }

        async Task PrepareAttachedPageAsync(CancellationToken cancellationToken)
        {
            _detached = false;

            var viewModel = ViewModel;
            if (viewModel != null)
                await viewModel.Library.LoadAvailableGenresAsync(cancellationToken);

            PrepareRows();
        }

        void PrepareChangedRows()
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            var signature = GetRowsSignature(viewModel);
            if (!_isRowsStale && signature == _preparedRowsSignature)
                return;

            PrepareRows();
            _isRowsStale = false;
            _preparedRowsSignature = signature;
        }

        static int GetRowsSignature(UploadViewModel viewModel)
        {
            var signature = new HashCode();
            foreach (var draft in viewModel.Batch.Drafts)
            {
                signature.Add(draft.Stage);
                signature.Add(draft.IsReady);
            }

            return signature.ToHashCode();
        }

        void PrepareRows()
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            foreach (var image in DraftItems
                .GetVisualDescendants()
                .OfType<Image>()
                .Where(image => image.Classes.Contains("draft-cover-preview")))
            {
                if (image.DataContext is UploadDraftViewModel draft && _previews.TryGetValue(draft, out var bitmap))
                    image.Source = bitmap;
            }

            foreach (var status in DraftItems
                .GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("draft-status")))
            {
                var tone = status.DataContext is UploadDraftViewModel draft
                    ? draft.Stage == UploadStage.Error
                        ? "error"
                        : draft.Stage == UploadStage.Processing
                            ? "processing"
                            : draft.Stage == UploadStage.Uploaded || draft.IsReady
                                ? "ready"
                                : "pending"
                    : "pending";
                foreach (var name in new[] { "pending", "ready", "processing", "error" })
                    status.Classes.Set(name, name == tone);
            }
        }

        void OnChooseAudioClicked(object? sender, RoutedEventArgs eventArgs)
        {
            _background.Run(_ => ChooseAudioAsync(), nameof(OnChooseAudioClicked));
        }

        async Task ChooseAudioAsync()
        {
            var viewModel = ViewModel;
            if (viewModel == null || viewModel.Batch.IsBusy)
                return;

            _filePickerCancellation?.Cancel();
            using var pickerCancellation = new CancellationTokenSource();
            _filePickerCancellation = pickerCancellation;
            try
            {
                await foreach (var asset in _filePicker.PickAudioFilesAsync(pickerCancellation.Token))
                {
                    if (_detached || pickerCancellation.IsCancellationRequested)
                        break;

                    viewModel.Batch.Add(asset);
                }
            }
            catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested)
            {
                // A newer picker or the detached page cancelled this one.
            }
            catch (Exception exception)
            {
                _errors.Record(exception, "Choose audio files");
                ShowError(UserFacingError.Describe(exception));
            }
            finally
            {
                if (ReferenceEquals(_filePickerCancellation, pickerCancellation))
                    _filePickerCancellation = null;
                if (!_detached)
                    EditorVisibilityChanged?.Invoke();
            }
        }

        async Task ChooseCoverAsync(UploadDraftViewModel draft)
        {
            if (!draft.IsEditable || ViewModel?.Batch.IsBusy == true)
                return;

            _filePickerCancellation?.Cancel();
            using var pickerCancellation = new CancellationTokenSource();
            _filePickerCancellation = pickerCancellation;
            try
            {
                var asset = await _filePicker.PickImageAsync(ImagePickerPurpose.UploadCover, pickerCancellation.Token);
                if (asset == null || _detached || pickerCancellation.IsCancellationRequested)
                    return;

                var bitmap = await CoverPreviewLoader.LoadAsync(asset, pickerCancellation.Token);

                if (_detached || pickerCancellation.IsCancellationRequested)
                {
                    bitmap.Dispose();
                    return;
                }

                var viewModel = ViewModel;
                if (viewModel == null || !ReferenceEquals(viewModel.Editor.Draft, draft))
                {
                    bitmap.Dispose();
                    return;
                }

                EditorCoverPreview.Source = bitmap;
                _editorPreview?.Dispose();
                _editorPreview = bitmap;
                viewModel.Editor.SetCover(asset);
            }
            catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested)
            {
                // A newer picker or the detached page cancelled this one.
            }
            catch (Exception exception)
            {
                _errors.Record(exception, "Open upload cover image");
                if (ViewModel?.Editor.Draft == draft)
                    ViewModel.Editor.ShowValidation(UserFacingError.Describe(exception));
            }
            finally
            {
                if (ReferenceEquals(_filePickerCancellation, pickerCancellation))
                    _filePickerCancellation = null;
            }
        }

        void OnEditorCoverClicked(object? sender, RoutedEventArgs eventArgs)
        {
            _background.Run(_ => ChooseEditorCoverAsync(), nameof(OnEditorCoverClicked));
        }

        async Task ChooseEditorCoverAsync()
        {
            var draft = ViewModel?.Editor.Draft;
            if (draft != null)
                await ChooseCoverAsync(draft);
        }

        void OnDraftRowReleased(object? sender, PointerReleasedEventArgs args)
        {
            if (args.InitialPressMouseButton == MouseButton.Left
                && args.Source is Visual source
                && !source.GetSelfAndVisualAncestors().Any(item => item is Button)
                && sender is Grid row
                && row.DataContext is UploadDraftViewModel draft)
            {
                row.Focus();
                OpenEditor(draft);
            }
        }

        void OnDraftRowKeyDown(object? sender, KeyEventArgs args)
        {
            if (sender is Grid row && ReferenceEquals(args.Source, row)
                && (args.Key == Key.Enter || args.Key == Key.Space) && row.DataContext is UploadDraftViewModel draft)
            {
                args.Handled = true;
                OpenEditor(draft);
            }
        }

        void OpenEditor(UploadDraftViewModel draft)
        {
            var viewModel = ViewModel;
            if (viewModel == null || !viewModel.OpenEditor(draft))
                return;

            EditorGenres.SetOptions(viewModel.Library.AvailableGenres);
            EditorGenres.SetSelected(draft.Tags);
            EditorCoverPreview.Source = _previews.GetValueOrDefault(draft);

            EditorVisibilityChanged?.Invoke();
        }

        void OnSaveEditorClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var viewModel = ViewModel;
            if (viewModel == null || !viewModel.Editor.TrySave())
                return;

            var draft = viewModel.Editor.Draft;
            if (draft == null)
                return;

            var preview = _editorPreview;
            if (preview != null)
            {
                if (_previews.Remove(draft, out var previous))
                    previous.Dispose();
                _previews[draft] = preview;
                _editorPreview = null;
                PrepareRows();
            }

            viewModel.Editor.Close();
        }

        void OnRemoveDraftClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Control senderControl && senderControl.Tag is UploadDraftViewModel draft)
                ViewModel?.RequestRemoval(draft);
        }

        void OnRemoveConfirmed()
        {
            var removed = ViewModel?.ConfirmRemoval();
            if (removed == null)
                return;

            if (_previews.Remove(removed, out var preview))
                preview.Dispose();
        }

        void ShowError(string message) => ViewModel?.ShowError(message);
    }
}
