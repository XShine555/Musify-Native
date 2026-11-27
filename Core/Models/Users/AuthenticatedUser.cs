namespace Musify.Native.Core.Models.Users
{
    public sealed record AuthenticatedUser(string Id, string Name)
    {
        public bool IsAdministrator { get; init; }
    }
}
