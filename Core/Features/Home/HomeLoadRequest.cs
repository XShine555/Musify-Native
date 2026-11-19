namespace Musify.Native.Core.Features.Home
{
    public readonly record struct HomeLoadRequest(int RequestId, string UserId, long SessionGeneration);
}
