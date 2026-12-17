using System.Text.Json;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Localization;

namespace Musify.Native.Core.Errors
{
    public static class UserFacingError
    {
        public static string Describe(Exception exception)
        {
            if (exception is UserMessageException userMessage)
                return userMessage.UserMessage;

            if (exception is MusifyApiException apiException && apiException.StatusCode.HasValue)
                return DescribeStatus(apiException.StatusCode.Value);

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
