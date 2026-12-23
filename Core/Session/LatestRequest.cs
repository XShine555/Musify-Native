using Musify.Native.Core.Api.Http;

namespace Musify.Native.Core.Session
{
    public sealed class LatestRequest(SessionState session, TimeProvider time)
    {
        CancellationTokenSource? _current;

        public void Cancel()
        {
            var current = _current;
            _current = null;
            current?.Cancel();
        }

        public async Task<RequestResult> RunAsync(
            Func<SessionLease, CancellationToken, Task> work,
            TimeSpan delay,
            CancellationToken cancellationToken)
        {
            Cancel();
            using var lease = session.Capture(AuthRequirement.Optional, cancellationToken);
            using var request = CancellationTokenSource.CreateLinkedTokenSource(lease.Token);
            _current = request;
            Exception? error = null;

            try
            {
                if (delay > TimeSpan.Zero)
                    await Task.Delay(delay, time, request.Token);

                await work(lease, request.Token);
            }
            catch (Exception exception)
            {
                error = request.IsCancellationRequested ? null : exception;
            }

            if (!ReferenceEquals(_current, request))
                return new RequestResult(IsLatest: false, Error: null);

            _current = null;

            return new RequestResult(IsLatest: true, error);
        }
    }
}
