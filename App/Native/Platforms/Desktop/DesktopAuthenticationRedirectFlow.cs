using System.Diagnostics;
using System.Net;
using System.Text;
using Native.Core.Services.Authentication;

namespace Native.Platforms.Desktop
{
    public sealed class DesktopAuthenticationRedirectFlow : IAuthenticationRedirectFlow
    {
        public async Task<Uri> WaitForCallbackAsync(Uri authorizationUri, Uri redirectUri, TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            if (redirectUri.Scheme != Uri.UriSchemeHttp || !redirectUri.IsLoopback || redirectUri.Port <= 0)
            {
                throw new InvalidOperationException(
                    "Desktop sign-in requires a registered HTTP loopback redirect URI with a fixed port.");
            }

            var prefix = $"{redirectUri.Scheme}://{redirectUri.Authority}/";
            using var listener = new HttpListener();
            listener.Prefixes.Add(prefix);
            listener.Start();

            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout);
            var callbackTask = WaitForLoopbackCallbackAsync(listener, redirectUri, timeoutSource.Token);

            Process.Start(new ProcessStartInfo(authorizationUri.AbsoluteUri) { UseShellExecute = true });

            return await callbackTask;
        }

        private static async Task<Uri> WaitForLoopbackCallbackAsync(HttpListener listener, Uri redirectUri,
            CancellationToken cancellationToken)
        {
            while (true)
            {
                var context = await listener.GetContextAsync().WaitAsync(cancellationToken);
                var callbackUri = context.Request.Url;

                if (callbackUri is null || !SameRedirect(callbackUri, redirectUri))
                {
                    context.Response.StatusCode = 404;
                    context.Response.Close();
                    continue;
                }

                context.Response.StatusCode = 200;
                context.Response.ContentType = "text/plain; charset=utf-8";
                var body = Encoding.UTF8.GetBytes("Sign-in completed. You can return to Musify.");
                await context.Response.OutputStream.WriteAsync(body, cancellationToken);
                context.Response.Close();

                return callbackUri;
            }
        }

        private static bool SameRedirect(Uri callbackUri, Uri redirectUri) =>
            string.Equals(callbackUri.Scheme, redirectUri.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(callbackUri.Host, redirectUri.Host, StringComparison.OrdinalIgnoreCase)
            && callbackUri.Port == redirectUri.Port
            && string.Equals(
                callbackUri.AbsolutePath.TrimEnd('/'),
                redirectUri.AbsolutePath.TrimEnd('/'),
                StringComparison.Ordinal);
    }
}
