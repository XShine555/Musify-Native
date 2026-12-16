namespace Musify.Native.Core.Authentication
{
    public sealed record OidcMetadata(Uri AuthorizationEndpoint, Uri TokenEndpoint, Uri UserInfoEndpoint);
}
