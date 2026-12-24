using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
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

        readonly IDialogStack _dialogs;

        readonly CoverPicker _cover;

        public UploadPage(
            IFilePickerService filePicker,
            BackgroundWork background,
            IErrorReporter errors,
            IDialogStack dialogs)
        {
            _filePicker = filePicker;
            _dialogs = dialogs;
            _cover = CoverPicker.Create(this, filePicker, background, errors, ImagePickerPurpose.UploadCover);
            InitializeComponent();
            DetachDialogs();
            UploadEmpty.ActionCommand = new RelayCommand(ChooseAudio);
            DataContextChanged += (_, _) => AttachViewModel();

            AttachedToVisualTree += (_, _) => ViewModel?.LoadGenresCommand.Execute(null);

            DetachedFromVisualTree += (_, _) =>
            {
                ViewModel?.AddFilesCommand.Cancel();
                ViewModel?.LoadGenresCommand.Cancel();
                _dialogs.Close(RemoveConfirmation);
                _dialogs.Close(DraftEditor);
                _cover.Clear();
            };
        }

        public bool IsEditorOpen => ViewModel?.Editor.IsOpen == true;

        public UploadBatchViewModel? Batch => ViewModel?.Batch;

        void DetachDialogs() => UploadDialogs.Children.Clear();

        void AttachViewModel()
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            DraftEditor.DataContext = viewModel;
            RemoveConfirmation.DataContext = viewModel;
            viewModel.Editor.PropertyChanged += OnEditorPropertyChanged;
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName != nameof(UploadDraftEditorViewModel.IsOpen))
                return;

            if (!IsEditorOpen)
                _cover.Clear();

            ShowDialog(DraftEditor, IsEditorOpen, DialogSize.FullPageOnPhone);
        }

        void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(UploadViewModel.IsRemovalOpen))
                ShowDialog(RemoveConfirmation, ViewModel?.IsRemovalOpen == true, DialogSize.Card);
        }

        void ShowDialog(Control dialog, bool isOpen, DialogSize size)
        {
            if (isOpen && ViewModel != null)
                _dialogs.Show(dialog, ViewModel, size);
            else
                _dialogs.Close(dialog);
        }

        void OnChooseAudioClicked(object? sender, RoutedEventArgs eventArgs) => ChooseAudio();

        void ChooseAudio()
        {
            ViewModel?.AddFilesCommand.Cancel();
            ViewModel?.AddFilesCommand.Execute(_filePicker);
        }

        void OnEditorCoverClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var viewModel = ViewModel;
            if (viewModel?.Editor.Draft?.IsEditable == true && !viewModel.Batch.IsBusy)
                _cover.Choose();
        }

        void ICoverPickerTarget.ShowCover(PickedCover cover) => ViewModel?.Editor.SetCover(cover.Asset);

        void ICoverPickerTarget.ClearCover()
        {
        }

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
                ViewModel?.OpenEditor(draft);
            }
        }

        void OnDraftRowKeyDown(object? sender, KeyEventArgs args)
        {
            if (sender is Grid row && ReferenceEquals(args.Source, row)
                && (args.Key == Key.Enter || args.Key == Key.Space) && row.DataContext is UploadDraftViewModel draft)
            {
                args.Handled = true;
                ViewModel?.OpenEditor(draft);
            }
        }

        void OnRemoveDraftClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Control senderControl && senderControl.Tag is UploadDraftViewModel draft)
                ViewModel?.RequestRemoval(draft);
        }
    }
}
