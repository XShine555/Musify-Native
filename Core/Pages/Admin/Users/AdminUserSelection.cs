namespace Musify.Native.Core.Pages.Admin.Users
{
    public enum AdminUserSelection
    {
        Unknown = 0,

        // One account is always chosen, as the owner of a playlist.
        One = 1,

        // Any number of accounts, as the owner filter; none keeps every owner.
        Many = 2
    }
}
