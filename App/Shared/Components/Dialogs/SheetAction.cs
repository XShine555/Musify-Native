namespace Musify.Native.Shared.Components.Dialogs
{
    public sealed record SheetAction(
        string Label,
        string? Icon,
        bool IsEnabled,
        Action? Invoke,
        IReadOnlyList<SheetAction>? Children = null)
    {
        public bool HasIcon => Icon != null;

        public bool HasChildren => Children is { Count: > 0 };
    }
}
