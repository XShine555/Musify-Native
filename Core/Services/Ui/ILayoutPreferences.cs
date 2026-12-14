namespace Musify.Native.Core.Services.Ui
{
    // Layout choices of this device that survive a restart, as the WebApp keeps them in a cookie.
    public interface ILayoutPreferences
    {
        bool IsSidebarCollapsed { get; }

        void SaveSidebarCollapsed(bool isCollapsed);
    }
}
