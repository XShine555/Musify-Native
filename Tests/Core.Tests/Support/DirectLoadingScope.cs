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

        public Task RunAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken) =>
            operation(cancellationToken);
    }
}
