using Musify.Native.Core.ViewModels;

namespace Musify.Native.Shared.Components.Dialogs
{
    public sealed record SheetLevel(string Title, IReadOnlyList<MenuAction> Actions);
}
