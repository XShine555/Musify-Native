namespace Musify.Native.Core.Authentication
{
    public sealed record TokenResponse(string AccessToken, string? RefreshToken, int ExpiresInSeconds);
}
