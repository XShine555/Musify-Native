using Musify.Native.Core.Api.Http;

namespace Musify.Native.Core.Session
{
    public sealed class LatestRequest(SessionState session, TimeProvider time)
    {
        readonly Lock _gate = new Lock();

        CancellationTokenSource? _current;

        public void Cancel()
        {
            lock (_gate)
                CancelCurrent();
        }

        public async Task<RequestResult> RunAsync(
            Func<SessionLease, CancellationToken, Task> work,
            TimeSpan delay,
            CancellationToken cancellationToken)
        {
            using var lease = session.Capture(AuthRequirement.Optional, cancellationToken);
            using var request = CancellationTokenSource.CreateLinkedTokenSource(lease.Token);
            Replace(request);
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

            return TryRelease(request)
                ? new RequestResult(IsLatest: true, error)
                : new RequestResult(IsLatest: false, Error: null);
        }

        void Replace(CancellationTokenSource request)
        {
            lock (_gate)
            {
                CancelCurrent();
                _current = request;
            }
        }

        bool TryRelease(CancellationTokenSource request)
        {
            lock (_gate)
            {
                if (!ReferenceEquals(_current, request))
                    return false;

                _current = null;

                return true;
            }
        }

        void CancelCurrent()
        {
            var current = _current;
            _current = null;
            current?.Cancel();
        }
    }
}
