namespace Native.Core.Services;

public interface IAuthenticationRedirectFlow
{
    void ValidateRedirectUri(Uri redirectUri) { }

    Task<Uri> WaitForCallbackAsync(Uri authorizationUri, Uri redirectUri, TimeSpan timeout, CancellationToken cancellationToken);
}
