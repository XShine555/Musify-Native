namespace Native.Core.Auth
{
    /// <summary>OAuth error codes that change how a rejected refresh token is handled.</summary>
    internal static class OidcErrorCodes
    {
        public const string InvalidGrant = "invalid_grant";

        public const string InvalidClient = "invalid_client";
    }
}
