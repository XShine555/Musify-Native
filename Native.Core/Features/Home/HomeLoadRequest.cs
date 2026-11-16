namespace Native.Core.Features.Home;

public readonly record struct HomeLoadRequest(int RequestId, string UserId, int AccountGeneration);
