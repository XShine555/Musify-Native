namespace Musify.Native.Core.Services.Ui
{
    // Tracks the operations that keep the app busy, so every screen shows one loading state.
    public interface ILoadingScope
    {
        event Action? LoadingChanged;

        bool IsLoading { get; }

        // Runs the operation as loading work. A failure is reported to the user instead of thrown.
        Task RunAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken);
    }
}
