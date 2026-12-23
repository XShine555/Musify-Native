using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Platform.Storage;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Shell.Services
{
    public sealed class AvaloniaFilePickerService(ITopLevelProvider topLevelProvider) : IFilePickerService
    {
        const long MaximumImageSizeBytes = 10 * 1024 * 1024;

        static readonly string[] _audioPatterns =
        [
            "*.mp3", "*.wav", "*.flac", "*.m4a", "*.aac", "*.ogg", "*.oga", "*.opus", "*.wma", "*.aiff", "*.aif"
        ];

        static readonly string[] _imagePatterns = ["*.jpg", "*.jpeg", "*.png", "*.webp"];

        public async IAsyncEnumerable<UploadAsset> PickAudioFilesAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var storageProvider = topLevelProvider.GetTopLevel()?.StorageProvider;
            if (storageProvider == null)
                yield break;

            var files = await OpenFilePickerAsync(storageProvider, new FilePickerOpenOptions
            {
                Title = UiText.ChooseSongs,
                AllowMultiple = true,
                FileTypeFilter = [new FilePickerFileType(UiText.AudioFiles) { Patterns = _audioPatterns }]
            }, cancellationToken);

            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return await CreateAssetAsync(
                    file,
                    "audio/",
                    UiText.ChooseSupportedFileWithReadableContent,
                    cancellationToken);
            }
        }

        public async Task<UploadAsset?> PickImageAsync(ImagePickerPurpose purpose, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var storageProvider = topLevelProvider.GetTopLevel()?.StorageProvider;
            if (storageProvider == null)
                return null;

            var files = await OpenFilePickerAsync(storageProvider, new FilePickerOpenOptions
            {
                Title = GetDialogTitle(purpose),
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType(UiText.ImageFiles) { Patterns = _imagePatterns }]
            }, cancellationToken);

            if (files.Count == 0)
                return null;

            var asset = await CreateAssetAsync(
                files[0],
                "image/",
                GetImageValidationMessage(purpose),
                cancellationToken);
            if (asset.SizeBytes > MaximumImageSizeBytes)
                throw new UserMessageException(GetOversizedImageMessage(purpose));

            return asset;
        }

        static async Task<IReadOnlyList<IStorageFile>> OpenFilePickerAsync(
            IStorageProvider storageProvider, FilePickerOpenOptions options, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await WaitForPickerResultAsync(() => storageProvider.OpenFilePickerAsync(options), cancellationToken);
        }

        static async Task<TResult> WaitForPickerResultAsync<TResult>(
            Func<Task<TResult>> startOperation,
            CancellationToken cancellationToken)
        {
            var operation = startOperation();
            if (!cancellationToken.CanBeCanceled)
                return await operation;

            try
            {
                return await operation.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                ObserveAbandonedOperation(operation);
                throw;
            }
        }

        static void ObserveAbandonedOperation(Task operation)
        {
            _ = operation.ContinueWith(
                static abandoned => _ = abandoned.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        static async Task<UploadAsset> CreateAssetAsync(
            IStorageFile file,
            string mediaPrefix,
            string invalidFileMessage,
            CancellationToken cancellationToken)
        {
            var extension = Path.GetExtension(file.Name).TrimStart('.').ToLowerInvariant();
            var contentType = GetContentType(extension);
            var properties = await WaitForPickerResultAsync(file.GetBasicPropertiesAsync, cancellationToken);
            var sizeBytes = Convert.ToInt64(properties.Size, CultureInfo.InvariantCulture);
            if (sizeBytes <= 0 || !contentType.StartsWith(mediaPrefix, StringComparison.Ordinal))
                throw new UserMessageException(invalidFileMessage);

            return new UploadAsset(file.Name, extension, contentType, sizeBytes, file.OpenReadAsync);
        }

        static string GetDialogTitle(ImagePickerPurpose purpose) => purpose switch
        {
            ImagePickerPurpose.UploadCover => UiText.ChooseCover,
            ImagePickerPurpose.PlaylistCover => UiText.ChooseAPlaylistCover,
            ImagePickerPurpose.AlbumCover => UiText.ChooseAnAlbumCover,
            ImagePickerPurpose.TrackCover => UiText.ChooseANewSongCover,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Unsupported image picker purpose.")
        };

        static string GetImageValidationMessage(ImagePickerPurpose purpose) =>
            purpose == ImagePickerPurpose.UploadCover
                ? UiText.ChooseSupportedFileWithReadableContent
                : UiText.ChooseReadableCoverSmallerThanTenMegabytes;

        static string GetOversizedImageMessage(ImagePickerPurpose purpose) =>
            purpose == ImagePickerPurpose.UploadCover
                ? UiText.ChooseCoverSmallerThanTenMegabytes
                : UiText.ChooseReadableCoverSmallerThanTenMegabytes;

        static string GetContentType(string extension) => extension switch
        {
            "jpg" => "image/jpeg",
            "jpeg" => "image/jpeg",
            "png" => "image/png",
            "webp" => "image/webp",
            "mp3" => "audio/mpeg",
            "wav" => "audio/wav",
            "flac" => "audio/flac",
            "m4a" => "audio/mp4",
            "aac" => "audio/aac",
            "ogg" => "audio/ogg",
            "oga" => "audio/ogg",
            "opus" => "audio/opus",
            "wma" => "audio/x-ms-wma",
            "aiff" => "audio/aiff",
            "aif" => "audio/aiff",
            _ => string.Empty
        };
    }
}
