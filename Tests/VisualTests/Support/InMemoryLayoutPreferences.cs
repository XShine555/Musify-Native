using Musify.Native.Core.Services.Ui;

namespace Musify.Native.VisualTests.Support
{
    sealed class InMemoryLayoutPreferences : ILayoutPreferences
    {
        public bool IsSidebarCollapsed { get; private set; }

        public void SaveSidebarCollapsed(bool isCollapsed) => IsSidebarCollapsed = isCollapsed;
    }
}
