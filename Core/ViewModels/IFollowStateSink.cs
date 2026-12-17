namespace Musify.Native.Core.ViewModels
{
    public interface IFollowStateSink
    {
        void ShowFollowState(string userId, bool isFollowing);
    }
}
