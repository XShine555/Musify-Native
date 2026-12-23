namespace Musify.Native.Shared.Components.Dialogs
{
    public sealed record SheetAction(
        string Label,
        string? Icon,
        bool IsEnabled,
        Action Invoke,
        IReadOnlyList<SheetAction> Children)
    {
        public SheetAction(string label, string? icon, bool isEnabled, Action invoke)
            : this(label, icon, isEnabled, invoke, [])
        {
        }

        public bool HasIcon => Icon != null;

        public bool HasChildren => Children.Count > 0;

        public static SheetAction Notice(string label) =>
            new SheetAction(label, icon: null, isEnabled: false, () =>
            {
            });
    }
}
