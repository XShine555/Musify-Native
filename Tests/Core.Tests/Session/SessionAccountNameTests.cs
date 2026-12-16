using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Authentication;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Tests.Session
{
    public sealed class SessionAccountNameTests
    {
        [Fact]
        public void SignedInAccountIsNamedAfterTheUser()
        {
            using var session = new SessionState(new FakeAuthenticationSession(new AuthenticatedUser("owner", "Owner")), NullLogger<SessionState>.Instance);

            Assert.Equal("Owner", session.AccountName);
        }

        [Fact]
        public void ConfiguredSessionWithoutUserIsNotSignedIn()
        {
            using var session = new SessionState(new FakeAuthenticationSession(null), NullLogger<SessionState>.Instance);

            Assert.Equal("Not signed in", session.AccountName);
        }

        [Fact]
        public void UnconfiguredSessionReportsThatSignInIsUnavailable()
        {
            using var session = new SessionState(new UnconfiguredAuthentication(), NullLogger<SessionState>.Instance);

            Assert.Equal("Sign in unavailable", session.AccountName);
        }
    }
}
