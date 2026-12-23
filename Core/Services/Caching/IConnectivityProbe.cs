namespace Musify.Native.Core.Services.Caching
{
    public interface IConnectivityProbe
    {
        Task ProbeAsync(CancellationToken cancellationToken);
    }
}
