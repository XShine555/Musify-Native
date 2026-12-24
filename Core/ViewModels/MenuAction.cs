using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.ViewModels
{
    public sealed record MenuAction
    {
        MenuAction(
            string label,
            IconKind icon,
            bool isEnabled,
            bool isSubmenu,
            Action invoke,
            IReadOnlyList<MenuAction> children)
        {
            Label = label;
            Icon = icon;
            IsEnabled = isEnabled;
            IsSubmenu = isSubmenu;
            Invoke = invoke;
            Children = children;
        }

        public string Label { get; }

        public IconKind Icon { get; }

        public bool HasIcon => Icon != IconKind.Unknown;

        public bool IsEnabled { get; }

        public bool IsSubmenu { get; }

        public Action Invoke { get; }

        public IReadOnlyList<MenuAction> Children { get; }

        public static MenuAction Create(string label, IconKind icon, bool isEnabled, Action invoke) =>
            new MenuAction(label, icon, isEnabled, isSubmenu: false, invoke, []);

        public static MenuAction Unavailable(string label, IconKind icon) =>
            new MenuAction(label, icon, isEnabled: false, isSubmenu: false, DoNothing, []);

        public static MenuAction Submenu(string label, IconKind icon, IReadOnlyList<MenuAction> children) =>
            new MenuAction(label, icon, isEnabled: children.Count > 0, isSubmenu: true, DoNothing, children);

        static void DoNothing()
        {
        }
    }
}
