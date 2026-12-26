using System.Threading.Channels;
using Microsoft.Extensions.Time.Testing;

namespace Musify.Native.Core.Tests.Support
{
    sealed class SignalingTimeProvider : FakeTimeProvider
    {
        static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

        readonly Channel<ITimer> _timers = Channel.CreateUnbounded<ITimer>();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            _timers.Writer.TryWrite(timer);

            return timer;
        }

        public Task WaitForTimerAsync(CancellationToken cancellationToken) =>
            _timers.Reader.ReadAsync(cancellationToken).AsTask().WaitAsync(_timeout, cancellationToken);
    }
}
