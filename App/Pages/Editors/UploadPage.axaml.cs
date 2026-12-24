using System.ComponentModel;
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
using Musify.Native.Services.Artwork;
using Musify.Native.Shared;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Pages.Editors
{
    public partial class UploadPage : View<UploadViewModel>, ICoverPickerTarget
    {
        readonly IFilePickerService _filePicker;

        readonly BackgroundWork _background;

        readonly IErrorReporter _errors;

        readonly IDialogStack _dialogs;

        readonly CoverPicker _cover;

        readonly Dictionary<UploadDraftViewModel, Bitmap> _previews = [];

        bool _detached;

        bool _isRowsStale = true;

        int _preparedRowsSignature;

        CancellationTokenSource? _filePickerCancellation;

        public bool IsEditorOpen => ViewModel?.Editor.IsOpen == true;

        public UploadBatchViewModel? Batch => ViewModel?.Batch;

        public UploadPage(
            IFilePickerService filePicker,
            BackgroundWork background,
            IErrorReporter errors,
            IDialogStack dialogs)
        {
            _filePicker = filePicker;
            _background = background;
            _errors = errors;
            _dialogs = dialogs;
            _cover = CoverPicker.Create(this, filePicker, background, errors, ImagePickerPurpose.UploadCover);
            InitializeComponent();
            DetachDialogs();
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
                _dialogs.Close(RemoveConfirmation);
                _dialogs.Close(DraftEditor);

                _cover.Clear();
                foreach (var preview in _previews.Values)
                    preview.Dispose();
                _previews.Clear();
            };
        }

        void DetachDialogs() => UploadDialogs.Children.Clear();

        void ShowDialog(Control dialog, bool isOpen, DialogSize size)
        {
            if (isOpen && ViewModel != null)
                _dialogs.Show(dialog, ViewModel, size);
            else
                _dialogs.Close(dialog);
        }

        void AttachViewModel()
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            _isRowsStale = true;

            DraftEditor.DataContext = viewModel;
            RemoveConfirmation.DataContext = viewModel;
            viewModel.Editor.Closed += _cover.Clear;
            viewModel.Editor.PropertyChanged += OnEditorPropertyChanged;
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(UploadDraftEditorViewModel.IsOpen))
                ShowDialog(DraftEditor, IsEditorOpen, DialogSize.FullPageOnPhone);
        }

        void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(UploadViewModel.IsRemovalOpen))
                ShowDialog(RemoveConfirmation, ViewModel?.IsRemovalOpen == true, DialogSize.Card);
        }

        async Task PrepareAttachedPageAsync(CancellationToken cancellationToken)
        {
            _detached = false;

            var viewModel = ViewModel;
            if (viewModel != null)
                await viewModel.Genres.LoadAsync(cancellationToken);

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
            _background.Run(ChooseAudioAsync, "Choose audio files");
        }

        async Task ChooseAudioAsync(CancellationToken cancellationToken)
        {
            var viewModel = ViewModel;
            if (viewModel == null || viewModel.Batch.IsBusy)
                return;

            _filePickerCancellation?.Cancel();
            using var pickerCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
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
            }
        }

        void OnEditorCoverClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var viewModel = ViewModel;
            if (viewModel?.Editor.Draft?.IsEditable == true && !viewModel.Batch.IsBusy)
                _cover.Choose();
        }

        void ICoverPickerTarget.ShowCover(PickedCover cover)
        {
            EditorCoverPreview.Source = cover.Preview;
            ViewModel?.Editor.SetCover(cover.Asset);
        }

        void ICoverPickerTarget.ClearCover() => EditorCoverPreview.Source = null;

        void ICoverPickerTarget.ShowCoverError(string message) => ViewModel?.Editor.ShowValidation(message);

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

            EditorGenres.SetOptions(viewModel.Genres.Genres);
            EditorGenres.SetSelected(draft.Tags);
            EditorCoverPreview.Source = _previews.GetValueOrDefault(draft);
        }

        void OnSaveEditorClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var viewModel = ViewModel;
            if (viewModel == null || !viewModel.Editor.TrySave())
                return;

            var draft = viewModel.Editor.Draft;
            if (draft == null)
                return;

            var preview = _cover.TakePreview();
            if (preview != null)
            {
                if (_previews.Remove(draft, out var previous))
                    previous.Dispose();
                _previews[draft] = preview;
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
