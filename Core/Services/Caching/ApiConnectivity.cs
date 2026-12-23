namespace Musify.Native.Core.Services.Caching
{
    public sealed class ApiConnectivity
    {
        int _isOffline;

        public bool IsOffline => Volatile.Read(ref _isOffline) == 1;

        public event Action<bool>? OfflineChanged;

        public void ReportReachable() => Update(isOffline: false);

        public void ReportUnreachable() => Update(isOffline: true);

        void Update(bool isOffline)
        {
            var next = isOffline ? 1 : 0;
            if (Interlocked.Exchange(ref _isOffline, next) == next)
                return;

            OfflineChanged?.Invoke(isOffline);
        }
    }
}
