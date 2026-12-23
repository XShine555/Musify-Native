using Musify.Native.Core.Api;

namespace Musify.Native.Core.Services.Caching
{
    public sealed class ApiConnectivityProbe(IMusifyApi api) : IConnectivityProbe
    {
        public async Task ProbeAsync(CancellationToken cancellationToken) =>
            await api.Listening.GetPlayBackConfigAsync(cancellationToken);
    }
}
