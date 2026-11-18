namespace Native.Core.Auth
{
    internal sealed record OidcMetadata(Uri AuthorizationEndpoint, Uri TokenEndpoint, Uri UserInfoEndpoint);
}
