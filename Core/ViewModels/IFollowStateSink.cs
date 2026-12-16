namespace Musify.Native.Core.ViewModels
{
    // Lists that show users learn from the profile page when the viewer follows or unfollows one.
    public interface IFollowStateSink
    {
        void ShowFollowState(string userId, bool isFollowing);
    }
}
