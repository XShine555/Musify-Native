using Musify.Native.Core.Pages.Shell;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class SessionTransitionTrackerTests
    {
        [Fact]
        public void NoTransitionIsRunningUntilOneBegins()
        {
            var tracker = new SessionTransitionTracker();

            Assert.False(tracker.IsOwnTransition);
            Assert.Equal(SessionTransition.None, tracker.Current);
        }

        [Fact]
        public void ASessionChangeDuringASignInIsOwnUntilTheScopeEnds()
        {
            var tracker = new SessionTransitionTracker();

            var scope = tracker.Begin(SessionTransition.SigningIn);

            Assert.True(tracker.IsOwnTransition);
            Assert.Equal(SessionTransition.SigningIn, tracker.Current);

            scope.Dispose();

            Assert.False(tracker.IsOwnTransition);
        }
    }
}
