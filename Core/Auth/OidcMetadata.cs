namespace Musify.Native.Core.Auth
{
    sealed record OidcMetadata(Uri AuthorizationEndpoint, Uri TokenEndpoint, Uri UserInfoEndpoint);
}
