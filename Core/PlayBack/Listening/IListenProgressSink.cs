namespace Musify.Native.Core.PlayBack.Listening
{
    // Where the audible time of a listen goes, and what happens when it cannot be delivered.
    public interface IListenProgressSink
    {
        Task SubmitAsync(Guid listenId, double playedSeconds, CancellationToken cancellationToken);

        void ReportFailure(Exception exception);
    }
}
