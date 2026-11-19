using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.State.Session
{
    public sealed record SessionChange
    {
        internal SessionChange(
            string? previousAccountId,
            string? accountId,
            AuthenticatedUser? currentUser,
            long generation,
            bool identityChanged)
        {
            PreviousAccountId = previousAccountId;
            AccountId = accountId;
            CurrentUser = currentUser;
            Generation = generation;
            IdentityChanged = identityChanged;
        }

        public string? PreviousAccountId { get; }

        public string? AccountId { get; }

        public AuthenticatedUser? CurrentUser { get; }

        public long Generation { get; }

        public bool IdentityChanged { get; }
    }
}
