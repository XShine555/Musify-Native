namespace Musify.Native.Core.Services.Ui
{
    public interface ILayoutPreferences
    {
        bool IsSidebarCollapsed { get; }

        void SaveSidebarCollapsed(bool isCollapsed);
    }
}
