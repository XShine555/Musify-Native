namespace Musify.Native.Core.Services.Ui
{
    public interface ILoadingScope
    {
        event Action? LoadingChanged;

        bool IsLoading { get; }

        Task<OperationOutcome> RunAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken cancellationToken);
    }
}
