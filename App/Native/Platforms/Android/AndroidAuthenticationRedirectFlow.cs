using Android.Content;
using Native.Core.Services.Authentication;

namespace Native.Platforms.Android
{
    public sealed class AndroidAuthenticationRedirectFlow : IAuthenticationRedirectFlow
    {
        private const string RegisteredRedirectUri = "com.musify.app://oauth/callback";

        private static AndroidAuthenticationRedirectFlow? _activeFlow;

        private TaskCompletionSource<Uri>? _pendingCallback;

        public void ValidateRedirectUri(Uri redirectUri)
        {
            if (!string.Equals(redirectUri.AbsoluteUri, RegisteredRedirectUri, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Android sign-in requires the registered redirect URI {RegisteredRedirectUri}.");
            }
        }

        public async Task<Uri> WaitForCallbackAsync(Uri authorizationUri, Uri redirectUri, TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            var callbackSource = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (Interlocked.CompareExchange(ref _activeFlow, this, null) is not null)
            {
                throw new InvalidOperationException("Another Android authentication redirect is already active.");
            }

            _pendingCallback = callbackSource;
            try
            {
                var intent = new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(authorizationUri.AbsoluteUri));
                intent.AddFlags(ActivityFlags.NewTask);
                global::Android.App.Application.Context.StartActivity(intent);

                using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutSource.CancelAfter(timeout);
                using var registration = timeoutSource.Token.Register(
                    () => callbackSource.TrySetCanceled(timeoutSource.Token));

                return await callbackSource.Task;
            }
            finally
            {
                _pendingCallback = null;
                Interlocked.CompareExchange(ref _activeFlow, null, this);
            }
        }

        public static bool HandleCallback(Uri callbackUri) =>
            Volatile.Read(ref _activeFlow)?.TrySetCallback(callbackUri) ?? false;

        private bool TrySetCallback(Uri callbackUri)
        {
            var pendingCallback = _pendingCallback;
            return pendingCallback is not null
                && !pendingCallback.Task.IsCompleted
                && pendingCallback.TrySetResult(callbackUri);
        }
    }
}
