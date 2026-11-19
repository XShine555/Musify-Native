namespace Musify.Native.Core.Api
{
    public sealed class MusifyApiException(HttpStatusCode statusCode, string message)
        : HttpRequestException(message, null, statusCode)
    {
    }
}
