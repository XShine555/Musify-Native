namespace Native.Core.Auth
{
    /// <summary>An OIDC endpoint rejected a request. The status code and the OAuth error code are kept for callers.</summary>
    internal sealed class OidcTokenEndpointException(HttpStatusCode statusCode, string? errorCode)
        : HttpRequestException($"The OIDC token endpoint returned HTTP {(int)statusCode}.", null, statusCode)
    {
        public string? ErrorCode { get; } = errorCode;
    }
}
