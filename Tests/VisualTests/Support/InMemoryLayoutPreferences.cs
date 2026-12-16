using Musify.Native.Core.Services.Ui;

namespace Musify.Native.VisualTests.Support
{
    // Keeps the layout choices in memory, so a capture never reads or writes the user's files.
    sealed class InMemoryLayoutPreferences : ILayoutPreferences
    {
        public bool IsSidebarCollapsed { get; private set; }

        public void SaveSidebarCollapsed(bool isCollapsed) => IsSidebarCollapsed = isCollapsed;
    }
}
