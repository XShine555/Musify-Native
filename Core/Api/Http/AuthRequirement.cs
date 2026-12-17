namespace Musify.Native.Core.Api.Http
{
    // Whether an API operation needs a signed-in account.
    public enum AuthRequirement
    {
        Unknown = 0,

        // The access token is attached when the user is signed in, and the request is sent without it otherwise.
        Optional,

        // The request is not sent without an access token.
        Required
    }
}
