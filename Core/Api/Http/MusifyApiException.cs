using Musify.Native.Core.Api.Contracts;

namespace Musify.Native.Core.Api.Http
{
    public sealed class MusifyApiException : HttpRequestException
    {
        public MusifyApiException(HttpStatusCode statusCode, string message)
            : base(message, null, statusCode)
        {
        }

        public MusifyApiException(HttpStatusCode statusCode, string message, ProblemDetails problem)
            : base(message, null, statusCode)
        {
            Problem = problem;
        }

        // Present only when the response carried a problem document. For diagnostics, not for display.
        public ProblemDetails? Problem { get; }
    }
}
