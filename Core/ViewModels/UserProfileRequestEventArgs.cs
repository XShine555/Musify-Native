namespace Musify.Native.Core.ViewModels
{
    public sealed class UserProfileRequestEventArgs(string userId) : EventArgs
    {
        public string UserId { get; } = userId;
    }
}
