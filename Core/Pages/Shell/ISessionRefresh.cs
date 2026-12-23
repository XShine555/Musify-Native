namespace Musify.Native.Core.Pages.Shell
{
    public interface ISessionRefresh
    {
        Task RefreshAsync(CancellationToken cancellationToken);
    }
}
