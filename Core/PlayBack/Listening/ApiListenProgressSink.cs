using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;

namespace Musify.Native.Core.PlayBack.Listening
{
    sealed class ApiListenProgressSink(IMusifyApi api, IErrorReporter errors) : IListenProgressSink
    {
        public Task SubmitAsync(Guid listenId, double playedSeconds, CancellationToken cancellationToken) =>
            api.Listening.RecordListeningProgressAsync(listenId, playedSeconds, cancellationToken);

        public void ReportFailure(Exception exception) => errors.Record(exception, "Submit listening progress");
    }
}
