using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Core.Pages.Shell
{
    // Page-level state the shell lays itself out by. Whether a page takes the whole window on a phone is decided by the
    // page that is open, not by the control that hosts it.
    public sealed class ShellLayoutViewModel : ObservableObject
    {
        readonly INavigationService _navigation;

        UploadBatchViewModel? _uploadBatch;

        bool _hasUploadDrafts;

        public ShellLayoutViewModel(INavigationService navigation)
        {
            _navigation = navigation;

            navigation.NavigationRequested += OnNavigationRequested;
        }

        public bool IsAlbumEditorOpen => _navigation.CurrentRoute == NativeRoute.AlbumEditor;

        public bool HasUploadDrafts
        {
            get => _hasUploadDrafts;
            private set => SetProperty(ref _hasUploadDrafts, value);
        }

        // Only the upload page that is shown has a batch; every other page clears it.
        public void ObserveUploadBatch(UploadBatchViewModel? batch)
        {
            if (_uploadBatch != null)
                _uploadBatch.PropertyChanged -= OnUploadBatchPropertyChanged;

            _uploadBatch = batch;

            if (_uploadBatch != null)
                _uploadBatch.PropertyChanged += OnUploadBatchPropertyChanged;

            HasUploadDrafts = _uploadBatch?.HasDrafts == true;
        }

        void OnNavigationRequested(NativeRoute route) => OnPropertyChanged(nameof(IsAlbumEditorOpen));

        void OnUploadBatchPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(UploadBatchViewModel.HasDrafts))
                HasUploadDrafts = _uploadBatch?.HasDrafts == true;
        }
    }
}
