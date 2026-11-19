namespace Musify.Native.Core.Services.Authentication
{
    public interface IAuthenticationRedirectFlow
    {
        void ValidateRedirectUri(Uri redirectUri)
        {
        }

        Task<Uri> WaitForCallbackAsync(
            Uri authorizationUri,
            Uri redirectUri,
            TimeSpan timeout,
            CancellationToken cancellationToken);
    }
}
