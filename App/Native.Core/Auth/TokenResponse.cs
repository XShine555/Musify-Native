namespace Native.Core.Auth
{
    internal sealed record TokenResponse(string AccessToken, string? RefreshToken, int ExpiresInSeconds);
}
