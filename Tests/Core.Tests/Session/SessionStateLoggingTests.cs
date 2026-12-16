using Microsoft.Extensions.Logging;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Session
{
    public sealed class SessionStateLoggingTests
    {
        [Fact]
        public void FailingObserverIsLoggedWithItsExceptionAndLaterObserversStillRun()
        {
            var logger = new RecordingLogger<SessionState>();
            var authentication = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));
            using var session = new SessionState(authentication, logger);
            var failure = new InvalidOperationException("observer failed");
            var laterObserverCalls = 0;
            session.Changed += _ => throw failure;
            session.Changed += _ => laterObserverCalls++;

            authentication.SetUser(new AuthenticatedUser("next", "Next"));

            var entry = Assert.Single(logger.Entries, logged => logged.Level == LogLevel.Error);
            Assert.Same(failure, entry.Exception);
            Assert.Equal(1, laterObserverCalls);
        }
    }
}
