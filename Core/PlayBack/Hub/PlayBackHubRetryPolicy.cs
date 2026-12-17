using Microsoft.AspNetCore.SignalR.Client;

namespace Musify.Native.Core.PlayBack.Hub
{
    // Keeps reconnecting for as long as the app runs, so a long outage does not end the presence.
    public sealed class PlayBackHubRetryPolicy : IRetryPolicy
    {
        static readonly TimeSpan[] _delays =
        [
            TimeSpan.Zero,
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(5),
            TimeSpan.FromSeconds(10),
            TimeSpan.FromSeconds(30)
        ];

        public TimeSpan? NextRetryDelay(RetryContext retryContext)
        {
            var index = (int)Math.Min(retryContext.PreviousRetryCount, _delays.Length - 1);

            return _delays[index];
        }
    }
}
