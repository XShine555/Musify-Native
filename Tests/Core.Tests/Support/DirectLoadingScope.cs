using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class DirectLoadingScope : ILoadingScope
    {
        public event Action? LoadingChanged
        {
            add
            {
            }
            remove
            {
            }
        }

        public bool IsLoading => false;

        public async Task<OperationOutcome> RunAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken cancellationToken)
        {
            await operation(cancellationToken);

            return OperationOutcome.Succeeded;
        }
    }
}
