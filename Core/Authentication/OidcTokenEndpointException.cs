namespace Musify.Native.Core.Authentication
{
    sealed class OidcTokenEndpointException(HttpStatusCode statusCode, string? errorCode)
        : HttpRequestException($"The OIDC token endpoint returned HTTP {(int)statusCode}.", null, statusCode)
    {
        public string? ErrorCode { get; } = errorCode;
    }
}
