namespace Musify.Native.Core.Auth
{
    sealed record TokenResponse(string AccessToken, string? RefreshToken, int ExpiresInSeconds);
}
