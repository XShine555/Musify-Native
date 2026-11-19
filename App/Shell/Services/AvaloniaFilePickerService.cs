using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Shell.Services
{
    public sealed class AvaloniaFilePickerService(Func<TopLevel?> getTopLevel) : IFilePickerService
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
            var storageProvider = getTopLevel()?.StorageProvider;
            if (storageProvider == null)
                yield break;

            var files = await OpenFilePickerAsync(storageProvider, new FilePickerOpenOptions
            {
                Title = "Choose songs",
                AllowMultiple = true,
                FileTypeFilter = [new FilePickerFileType("Audio files") { Patterns = _audioPatterns }]
            }, cancellationToken);

            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return await CreateAssetAsync(file, isImage: false, purpose: null, cancellationToken);
            }
        }

        public async Task<UploadAsset?> PickImageAsync(ImagePickerPurpose purpose, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var storageProvider = getTopLevel()?.StorageProvider;
            if (storageProvider == null)
                return null;

            var files = await OpenFilePickerAsync(storageProvider, new FilePickerOpenOptions
            {
                Title = GetDialogTitle(purpose),
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("Image files") { Patterns = _imagePatterns }]
            }, cancellationToken);

            if (files.Count == 0)
                return null;

            cancellationToken.ThrowIfCancellationRequested();
            return await CreateAssetAsync(files[0], isImage: true, purpose, cancellationToken);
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
            // The picker keeps running after the caller stops waiting; reading the exception keeps it observed.
            // The continuation must run even when the caller was cancelled, so it uses no token.
            _ = operation.ContinueWith(
                static abandoned => _ = abandoned.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        static async Task<UploadAsset> CreateAssetAsync(
            IStorageFile file, bool isImage, ImagePickerPurpose? purpose, CancellationToken cancellationToken)
        {
            var extension = Path.GetExtension(file.Name).TrimStart('.').ToLowerInvariant();
            var contentType = GetContentType(extension);
            var properties = await WaitForPickerResultAsync(() => file.GetBasicPropertiesAsync(), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            var sizeBytes = Convert.ToInt64(properties.Size, CultureInfo.InvariantCulture);
            if (sizeBytes <= 0
                || contentType.Length == 0
                || isImage != contentType.StartsWith("image/", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    isImage ? GetImageValidationMessage(purpose) : "Choose a supported file with readable content.");
            }

            if (isImage && sizeBytes > MaximumImageSizeBytes)
            {
                throw new InvalidOperationException(GetOversizedImageMessage(purpose));
            }

            return new UploadAsset(file.Name, extension, contentType, sizeBytes, file.OpenReadAsync);
        }

        static string GetDialogTitle(ImagePickerPurpose purpose) => purpose switch
        {
            ImagePickerPurpose.UploadCover => "Choose cover",
            ImagePickerPurpose.PlaylistCover => "Choose a playlist cover",
            ImagePickerPurpose.AlbumCover => "Choose an album cover",
            ImagePickerPurpose.TrackCover => "Choose a new song cover",
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Unsupported image picker purpose.")
        };

        static string GetImageValidationMessage(ImagePickerPurpose? purpose) =>
            purpose == ImagePickerPurpose.UploadCover
                ? "Choose a supported file with readable content."
                : "Choose a cover smaller than 10 MB with readable content.";

        static string GetOversizedImageMessage(ImagePickerPurpose? purpose) =>
            purpose == ImagePickerPurpose.UploadCover
                ? "Choose a cover smaller than 10 MB."
                : "Choose a cover smaller than 10 MB with readable content.";

        static string GetContentType(string extension) => extension switch
        {
            "jpg" or "jpeg" => "image/jpeg",
            "png" => "image/png",
            "webp" => "image/webp",
            "mp3" => "audio/mpeg",
            "wav" => "audio/wav",
            "flac" => "audio/flac",
            "m4a" => "audio/mp4",
            "aac" => "audio/aac",
            "ogg" or "oga" => "audio/ogg",
            "opus" => "audio/opus",
            "wma" => "audio/x-ms-wma",
            "aiff" or "aif" => "audio/aiff",
            _ => string.Empty
        };
    }
}
