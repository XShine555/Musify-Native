using System.Net;
using System.Text.Json;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;

namespace Musify.Native.Core.Tests.Errors
{
    public sealed class UserFacingErrorTests
    {
        [Theory]
        [InlineData(HttpStatusCode.Unauthorized, UiText.SessionExpired)]
        [InlineData(HttpStatusCode.Forbidden, UiText.AccessDenied)]
        [InlineData(HttpStatusCode.NotFound, UiText.ItemNoLongerExists)]
        [InlineData(HttpStatusCode.Conflict, UiText.ItemChangedElsewhere)]
        [InlineData(HttpStatusCode.TooManyRequests, UiText.TooManyRequests)]
        [InlineData(HttpStatusCode.BadRequest, UiText.RequestRejected)]
        [InlineData(HttpStatusCode.UnprocessableEntity, UiText.RequestRejected)]
        [InlineData(HttpStatusCode.InternalServerError, UiText.ServiceUnavailable)]
        [InlineData(HttpStatusCode.BadGateway, UiText.ServiceUnavailable)]
        [InlineData(HttpStatusCode.ServiceUnavailable, UiText.ServiceUnavailable)]
        [InlineData(HttpStatusCode.Gone, UiText.UnexpectedError)]
        public void ApiFailureIsDescribedByItsStatusCode(HttpStatusCode statusCode, string expected)
        {
            var exception = new MusifyApiException(statusCode, "Musify request failed with a private detail.");

            Assert.Equal(expected, UserFacingError.Describe(exception));
        }

        [Fact]
        public void MessageMeantForTheUserIsShownAsItIs()
        {
            var exception = new UserMessageException("Choose a cover first.");

            Assert.Equal("Choose a cover first.", UserFacingError.Describe(exception));
        }

        [Fact]
        public void SignInRequiredHasItsOwnMessage()
        {
            Assert.Equal(UiText.SignInRequired, UserFacingError.Describe(new SignInRequiredException()));
        }

        [Fact]
        public void UserMessageSurvivesWhenItWrapsTheCauseOfTheFailure()
        {
            var exception = new UserMessageException("The album could not be saved.", new HttpRequestException("host down"));

            Assert.Equal("The album could not be saved.", UserFacingError.Describe(exception));
        }

        [Fact]
        public void NetworkFailureIsDescribedAsAnUnreachableService()
        {
            Assert.Equal(UiText.ServiceUnreachable, UserFacingError.Describe(new HttpRequestException("socket closed")));
        }

        [Fact]
        public void TimeoutIsDescribedAsATimedOutRequest()
        {
            Assert.Equal(UiText.RequestTimedOut, UserFacingError.Describe(new TaskCanceledException("timeout")));
            Assert.Equal(UiText.RequestTimedOut, UserFacingError.Describe(new TimeoutException()));
        }

        [Fact]
        public void MalformedResponseIsDescribedAsUnexpected()
        {
            Assert.Equal(UiText.UnexpectedResponse, UserFacingError.Describe(new InvalidDataException("bad page")));
            Assert.Equal(UiText.UnexpectedResponse, UserFacingError.Describe(new JsonException("bad json")));
        }

        [Fact]
        public void FileFailuresAreDescribedWithoutThePath()
        {
            var denied = new UnauthorizedAccessException("Access to C:\\secret.png is denied.");
            var unreadable = new IOException("Cannot read C:\\secret.png.");

            Assert.Equal(UiText.FileAccessDenied, UserFacingError.Describe(denied));
            Assert.Equal(UiText.FileCouldNotBeRead, UserFacingError.Describe(unreadable));
        }

        [Fact]
        public void AnyOtherFailureNeverRevealsItsMessage()
        {
            var text = UserFacingError.Describe(new InvalidOperationException("Value of _internalField was null."));

            Assert.Equal(UiText.UnexpectedError, text);
        }
    }
}
