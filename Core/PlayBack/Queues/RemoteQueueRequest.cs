namespace Musify.Native.Core.PlayBack.Queues
{
    public sealed class RemoteQueueRequest(long epoch, CancellationTokenSource cancellation) : IDisposable
    {
        public long Epoch => epoch;

        public CancellationToken Token { get; } = cancellation.Token;

        public void Dispose() => cancellation.Dispose();
    }
}
