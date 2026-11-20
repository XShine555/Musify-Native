namespace Musify.Native.Core.Pages.Home
{
    public readonly record struct HomeLoadRequest(int RequestId, string UserId, long SessionGeneration);
}
