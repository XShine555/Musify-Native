using Android.Content;
using Musify.Native.Core.Services.Authentication;

namespace Musify.Native.Platforms.Android
{
    public sealed class AndroidAuthenticationRedirectFlow : IAuthenticationRedirectFlow
    {
        const string RegisteredRedirectUri = "com.musify.app://oauth/callback";

        readonly Lock _gate = new Lock();

        TaskCompletionSource<Uri>? _pendingCallback;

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

            lock (_gate)
            {
                if (_pendingCallback != null)
                    throw new InvalidOperationException("Another Android authentication redirect is already active.");

                _pendingCallback = callbackSource;
            }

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
                lock (_gate)
                {
                    _pendingCallback = null;
                }
            }
        }

        // Called by the activity when the browser returns to the registered redirect URI.
        public bool HandleCallback(Uri callbackUri)
        {
            TaskCompletionSource<Uri>? pendingCallback;

            lock (_gate)
            {
                pendingCallback = _pendingCallback;
            }

            return pendingCallback != null
                && !pendingCallback.Task.IsCompleted
                && pendingCallback.TrySetResult(callbackUri);
        }
    }
}
