namespace Musify.Native.Core.Pages.Library
{
    public interface ILibraryShell
    {
        bool IsLoading { get; }

        string ErrorMessage { get; }

        Task RunLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);

        // Same as RunLoadingAsync, but also shows the shell loading indicator over the page.
        Task RunPageLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
            RunLoadingAsync(action, cancellationToken);

        void SetError(Exception exception);

        void ClearError();

        string? ArtistForOwner(string ownerId);
    }
}
