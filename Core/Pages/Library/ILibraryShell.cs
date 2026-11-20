namespace Musify.Native.Core.Pages.Library
{
    public interface ILibraryShell
    {
        bool IsLoading { get; }

        string ErrorMessage { get; }

        Task RunLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);

        void SetError(Exception exception);

        void ClearError();

        string? ArtistForOwner(string ownerId);
    }
}
