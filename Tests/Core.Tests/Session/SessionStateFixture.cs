using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Session
{
    public sealed class SessionStateFixture : ScenarioFixture
    {
        protected override async Task RunAsync()
        {
            CheckEpochAndIdentityChanges();
            await CheckLeaseCancellationAndStaleResponsesAsync();
            await CheckAuthenticationTransitionsAndDisposalAsync();
        }

        void CheckEpochAndIdentityChanges()
        {
            var user = new AuthenticatedUser("account-1", "First Name");
            var authentication = new FakeAuthenticationSession(user);
            using var state = new SessionState(authentication, NullLogger<SessionState>.Instance);
            Check(state.IsConfigured && state.CurrentUser == user && state.AccountId == user.Id && state.Generation == 0,
                "Initial session snapshot");

            using var firstLease = state.Capture(
                AuthRequirement.Required,
                cancellationToken: TestContext.Current.CancellationToken);
            SessionChange? observedChange = null;
            var oldLeaseInvalidatedBeforeNotification = false;
            state.Changed += change =>
            {
                observedChange = change;
                oldLeaseInvalidatedBeforeNotification = !firstLease.IsCurrent && firstLease.Token.IsCancellationRequested;
            };

            var renamedUser = user with { Name = "Updated Name" };
            authentication.SetCurrentUser(renamedUser);

            Check(state.Generation == 1 && state.CurrentUser == renamedUser && observedChange != null
                && !observedChange.IdentityChanged && observedChange.PreviousAccountId == "account-1"
                && observedChange.Generation == 1,
                "Same-account event advances epoch and preserves identity");
            Check(oldLeaseInvalidatedBeforeNotification,
                "Changed observes the previous lease already invalidated and canceled");

            using var secondLease = state.Capture(
                AuthRequirement.Required,
                cancellationToken: TestContext.Current.CancellationToken);
            authentication.SetCurrentUser(new AuthenticatedUser("account-2", "Second User"));

            Check(state.Generation == 2 && secondLease.Token.IsCancellationRequested && observedChange != null
                && observedChange.IdentityChanged && observedChange.PreviousAccountId == "account-1"
                && observedChange.AccountId == "account-2" && observedChange.Generation == 2,
                "Account switch advances epoch and reports identity change");

            authentication.SetCurrentUser(null);

            Check(state.Generation == 3 && state.AccountId == null && observedChange != null
                && observedChange.IdentityChanged && observedChange.PreviousAccountId == "account-2"
                && observedChange.AccountId == null && observedChange.Generation == 3,
                "Sign-out is an identity change");

            authentication.SetCurrentUser(null);

            Check(state.Generation == 4 && observedChange != null
                && !observedChange.IdentityChanged && observedChange.AccountId == null && observedChange.Generation == 4,
                "Repeated anonymous event advances epoch without changing identity");

            var rejected = false;
            try
            {
                state.Capture(AuthRequirement.Required, cancellationToken: TestContext.Current.CancellationToken).Dispose();
            }
            catch (SignInRequiredException)
            {
                rejected = true;
            }

            Check(rejected, "Signed-in lease requirement is enforced");
        }

        async Task CheckLeaseCancellationAndStaleResponsesAsync()
        {
            var authentication = new FakeAuthenticationSession(new AuthenticatedUser("account-1", "First User"));
            using var state = new SessionState(authentication, NullLogger<SessionState>.Instance);

            using var callerCancellation = new CancellationTokenSource();
            using var callerLease = state.Capture(AuthRequirement.Required, callerCancellation.Token);
            await callerCancellation.CancelAsync();

            Check(callerLease.Token.IsCancellationRequested && !callerLease.IsCurrent,
                "Caller cancellation invalidates its lease");
            Check(ThrowsStale(callerLease), "Caller-canceled lease rejects commit");

            using var successfulLease = state.Capture(
                AuthRequirement.Required,
                cancellationToken: TestContext.Current.CancellationToken);
            authentication.SetCurrentUser(new AuthenticatedUser("account-2", "Second User"));
            var successWasCommitted = false;
            try
            {
                var response = await CompleteIgnoringCancellationAsync(successfulLease.Token);
                successfulLease.ThrowIfStale();
                successWasCommitted = response == "late success";
            }
            catch (OperationCanceledException)
            {
            }

            Check(!successWasCommitted, "Ignored cancellation cannot commit a late successful response");

            using var failedLease = state.Capture(
                AuthRequirement.Required,
                cancellationToken: TestContext.Current.CancellationToken);
            authentication.SetCurrentUser(new AuthenticatedUser("account-3", "Third User"));
            var staleFailureWasSuppressed = false;
            try
            {
                await FailIgnoringCancellationAsync(failedLease.Token);
            }
            catch (Exception) when (!failedLease.IsCurrent)
            {
                try
                {
                    failedLease.ThrowIfStale();
                }
                catch (OperationCanceledException)
                {
                    staleFailureWasSuppressed = true;
                }
            }

            Check(staleFailureWasSuppressed, "Ignored cancellation cannot surface a late stale failure");
        }

        async Task CheckAuthenticationTransitionsAndDisposalAsync()
        {
            var authentication = new FakeAuthenticationSession(null);
            var state = new SessionState(authentication, NullLogger<SessionState>.Instance);
            var user = new AuthenticatedUser("account-1", "First User");

            var signInRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationToken signInToken = default;
            authentication.SignInHandler = async token =>
            {
                authentication.SetCurrentUser(user);
                signInToken = token;
                await signInRelease.Task.WaitAsync(token);
            };

            var signIn = state.SignInAsync(cancellationToken: TestContext.Current.CancellationToken);
            Check(signInToken.CanBeCanceled && !signInToken.IsCancellationRequested,
                "Expected sign-in change does not cancel its transition token");

            signInRelease.SetResult();
            await signIn;

            var restoreRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationToken restoreToken = default;
            authentication.RestoreHandler = async token =>
            {
                authentication.SetCurrentUser(user with { Name = "Restored User" });
                restoreToken = token;
                await restoreRelease.Task.WaitAsync(token);
            };

            var restore = state.RestoreSessionAsync(cancellationToken: TestContext.Current.CancellationToken);
            Check(restoreToken.CanBeCanceled && !restoreToken.IsCancellationRequested,
                "Same-account restore change does not cancel its transition token");

            restoreRelease.SetResult();
            await restore;

            var signInStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationToken pendingToken = default;
            authentication.SignInHandler = async token =>
            {
                pendingToken = token;
                signInStarted.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            };

            var pendingSignIn = state.SignInAsync(cancellationToken: TestContext.Current.CancellationToken);
            await signInStarted.Task;

            var generationAtDispose = state.Generation;
            state.Dispose();

            var canceledAtDisposal = false;
            try
            {
                await pendingSignIn;
            }
            catch (OperationCanceledException)
            {
                canceledAtDisposal = true;
            }

            Check(canceledAtDisposal && pendingToken.IsCancellationRequested, "Disposal cancels a pending auth transition");

            state.Dispose();
            authentication.SetCurrentUser(new AuthenticatedUser("account-2", "After Dispose"));

            Check(state.Generation == generationAtDispose, "Dispose is idempotent and unsubscribes authentication events");
        }

        static bool ThrowsStale(SessionLease lease)
        {
            try
            {
                lease.ThrowIfStale();
            }
            catch (OperationCanceledException)
            {
                return true;
            }

            return false;
        }

        static Task<string> CompleteIgnoringCancellationAsync(CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            return Task.FromResult("late success");
        }

        static async Task FailIgnoringCancellationAsync(CancellationToken cancellationToken)
        {
            _ = cancellationToken;
            await Task.Yield();
            throw new InvalidOperationException("late failure");
        }
    }
}
