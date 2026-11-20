namespace Musify.Native.Core.Auth
{
    public sealed record OidcMetadata(Uri AuthorizationEndpoint, Uri TokenEndpoint, Uri UserInfoEndpoint);
}
