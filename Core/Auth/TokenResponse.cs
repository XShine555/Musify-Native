namespace Musify.Native.Core.Auth
{
    public sealed record TokenResponse(string AccessToken, string? RefreshToken, int ExpiresInSeconds);
}
