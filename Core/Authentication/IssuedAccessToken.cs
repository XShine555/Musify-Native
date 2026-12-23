namespace Musify.Native.Core.Authentication
{
    sealed record IssuedAccessToken(string Value, DateTimeOffset ExpiresAt);
}
