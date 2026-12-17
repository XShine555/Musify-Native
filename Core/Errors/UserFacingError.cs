using System.Text.Json;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Localization;

namespace Musify.Native.Core.Errors
{
    // Turns a failure into text that is safe to show. The message of an arbitrary exception is a diagnostic: it can
    // name hosts, paths or server internals, so it is logged where the failure is handled and never displayed.
    public static class UserFacingError
    {
        public static string Describe(Exception exception)
        {
            if (exception is UserMessageException userMessage)
                return userMessage.UserMessage;

            if (exception is MusifyApiException apiException && apiException.StatusCode.HasValue)
                return DescribeStatus(apiException.StatusCode.Value);

            // A timeout surfaces as a cancelled task. Cancellation requested by the caller is handled before it gets here.
            if (exception is TaskCanceledException || exception is TimeoutException)
                return UiText.RequestTimedOut;

            if (exception is HttpRequestException)
                return UiText.ServiceUnreachable;

            if (exception is InvalidDataException || exception is JsonException)
                return UiText.UnexpectedResponse;

            if (exception is UnauthorizedAccessException)
                return UiText.FileAccessDenied;

            if (exception is IOException)
                return UiText.FileCouldNotBeRead;

            return UiText.UnexpectedError;
        }

        static string DescribeStatus(HttpStatusCode statusCode)
        {
            var status = (int)statusCode;
            if (status >= 500)
                return UiText.ServiceUnavailable;

            return statusCode switch
            {
                HttpStatusCode.Unauthorized => UiText.SessionExpired,
                HttpStatusCode.Forbidden => UiText.AccessDenied,
                HttpStatusCode.NotFound => UiText.ItemNoLongerExists,
                HttpStatusCode.Conflict => UiText.ItemChangedElsewhere,
                HttpStatusCode.TooManyRequests => UiText.TooManyRequests,
                HttpStatusCode.BadRequest => UiText.RequestRejected,
                HttpStatusCode.UnprocessableEntity => UiText.RequestRejected,
                _ => UiText.UnexpectedError
            };
        }
    }
}
