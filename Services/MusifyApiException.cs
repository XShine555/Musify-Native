namespace Native.Services
{
    public sealed class MusifyApiException(HttpStatusCode statusCode, string message)
        : HttpRequestException(message, null, statusCode)
    {
    }
}
