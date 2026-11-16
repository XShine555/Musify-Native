using Native.Core.Models;
using Native.Core.Services;
using Native.Core.State;

namespace Native.Tests;

internal static class SessionStateChecks
{
    public static async Task RunAsync()
    {
        CheckEpochAndIdentityChanges();
        await CheckLeaseCancellationAndStaleResponsesAsync();
        await CheckAuthenticationTransitionsAndDisposalAsync();
        Console.WriteLine("PASS: Session state epochs, leases and transition lifetimes.");
    }

    private static void CheckEpochAndIdentityChanges()
    {
        var user = new AuthenticatedUser("account-1", "First Name");
        var authentication = new FakeAuthenticationSession(user);
        using var state = new SessionState(authentication);
        Assert(state.IsConfigured && state.CurrentUser == user && state.AccountId == user.Id && state.Generation == 0,
            "Initial session snapshot");

        using var firstLease = state.Capture(requireSignedIn: true);
        SessionChange? observedChange = null;
        var oldLeaseInvalidatedBeforeNotification = false;
        state.Changed += change =>
        {
            observedChange = change;
            oldLeaseInvalidatedBeforeNotification = !firstLease.IsCurrent && firstLease.Token.IsCancellationRequested;
        };

        var renamedUser = user with { Name = "Updated Name" };
        authentication.SetCurrentUser(renamedUser);
        Assert(state.Generation == 1 && state.CurrentUser == renamedUser && observedChange is
            { IdentityChanged: false, PreviousAccountId: "account-1", AccountId: "account-1", Generation: 1 },
            "Same-account event advances epoch and preserves identity");
        Assert(oldLeaseInvalidatedBeforeNotification, "Changed observes the previous lease already invalidated and canceled");

        using var secondLease = state.Capture(requireSignedIn: true);
        authentication.SetCurrentUser(new AuthenticatedUser("account-2", "Second User"));
        Assert(state.Generation == 2 && secondLease.Token.IsCancellationRequested && observedChange is
            { IdentityChanged: true, PreviousAccountId: "account-1", AccountId: "account-2", Generation: 2 },
            "Account switch advances epoch and reports identity change");

        authentication.SetCurrentUser(null);
        Assert(state.Generation == 3 && state.AccountId is null && observedChange is
            { IdentityChanged: true, PreviousAccountId: "account-2", AccountId: null, Generation: 3 },
            "Sign-out is an identity change");

        authentication.SetCurrentUser(null);
        Assert(state.Generation == 4 && observedChange is { IdentityChanged: false, AccountId: null, Generation: 4 },
            "Repeated anonymous event advances epoch without changing identity");

        var rejected = false;
        try
        {
            state.Capture(requireSignedIn: true).Dispose();
        }
        catch (InvalidOperationException)
        {
            rejected = true;
        }

        Assert(rejected, "Signed-in lease requirement is enforced");
    }

    private static async Task CheckLeaseCancellationAndStaleResponsesAsync()
    {
        var authentication = new FakeAuthenticationSession(new AuthenticatedUser("account-1", "First User"));
        using var state = new SessionState(authentication);

        using var callerCancellation = new CancellationTokenSource();
        using var callerLease = state.Capture(callerCancellation.Token, requireSignedIn: true);
        callerCancellation.Cancel();
        Assert(callerLease.Token.IsCancellationRequested && !callerLease.IsCurrent, "Caller cancellation invalidates its lease");
        AssertThrowsStale(callerLease, "Caller-canceled lease rejects commit");

        using var successfulLease = state.Capture(requireSignedIn: true);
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

        Assert(!successWasCommitted, "Ignored cancellation cannot commit a late successful response");

        using var failedLease = state.Capture(requireSignedIn: true);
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

        Assert(staleFailureWasSuppressed, "Ignored cancellation cannot surface a late stale failure");
    }

    private static async Task CheckAuthenticationTransitionsAndDisposalAsync()
    {
        var authentication = new FakeAuthenticationSession(null);
        var state = new SessionState(authentication);
        var user = new AuthenticatedUser("account-1", "First User");

        var signInRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken signInToken = default;
        authentication.SignInHandler = async token =>
        {
            authentication.SetCurrentUser(user);
            signInToken = token;
            await signInRelease.Task.WaitAsync(token);
        };
        var signIn = state.SignInAsync();
        Assert(signInToken.CanBeCanceled && !signInToken.IsCancellationRequested,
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
        var restore = state.RestoreSessionAsync();
        Assert(restoreToken.CanBeCanceled && !restoreToken.IsCancellationRequested,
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
        var pendingSignIn = state.SignInAsync();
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

        Assert(canceledAtDisposal && pendingToken.IsCancellationRequested, "Disposal cancels a pending auth transition");
        state.Dispose();
        authentication.SetCurrentUser(new AuthenticatedUser("account-2", "After Dispose"));
        Assert(state.Generation == generationAtDispose, "Dispose is idempotent and unsubscribes authentication events");
    }

    private static Task<string> CompleteIgnoringCancellationAsync(CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        return Task.FromResult("late success");
    }

    private static async Task FailIgnoringCancellationAsync(CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        await Task.Yield();
        throw new InvalidOperationException("late failure");
    }

    private static void AssertThrowsStale(SessionLease lease, string message)
    {
        try
        {
            lease.ThrowIfStale();
        }
        catch (OperationCanceledException)
        {
            return;
        }

        throw new Exception("Session state check failed: " + message);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception("Session state check failed: " + message);
    }

    private sealed class FakeAuthenticationSession(AuthenticatedUser? currentUser) : IAuthenticationSession
    {
        public AuthenticatedUser? CurrentUser { get; private set; } = currentUser;
        public bool IsConfigured => true;
        public Func<CancellationToken, Task>? SignInHandler { get; set; }
        public Func<CancellationToken, Task>? RestoreHandler { get; set; }
        public event EventHandler? CurrentUserChanged;

        public Task SignInAsync(CancellationToken cancellationToken = default) =>
            SignInHandler?.Invoke(cancellationToken) ?? Task.CompletedTask;

        public Task SignOutAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SetCurrentUser(null);
            return Task.CompletedTask;
        }

        public Task RestoreSessionAsync(CancellationToken cancellationToken = default) =>
            RestoreHandler?.Invoke(cancellationToken) ?? Task.CompletedTask;

        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<string?>(null);

        public void SetCurrentUser(AuthenticatedUser? user)
        {
            CurrentUser = user;
            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
