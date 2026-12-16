using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.Tests.Support
{
    // Runs the operation as it is, so a test sees the failures the shell would report.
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

        public Task RunAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken) =>
            operation(cancellationToken);
    }
}
