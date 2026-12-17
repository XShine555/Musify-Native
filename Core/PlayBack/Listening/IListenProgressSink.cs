namespace Musify.Native.Core.PlayBack.Listening
{
    public interface IListenProgressSink
    {
        Task SubmitAsync(Guid listenId, double playedSeconds, CancellationToken cancellationToken);

        void ReportFailure(Exception exception);
    }
}
