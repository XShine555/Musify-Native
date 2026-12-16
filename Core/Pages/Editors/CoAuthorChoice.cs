using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.CoAuthors;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed record CoAuthorChoice(string UserId, string Name, CoAuthorStatus Status)
    {
        public string Label => Status == CoAuthorStatus.Pending
            ? UiTextFormatter.Format(UiText.PendingCoAuthorFormat, Name)
            : Name;

        public bool IsPending => Status == CoAuthorStatus.Pending;

        public string StatusText => IsPending ? UiText.Pending : string.Empty;

        public string RemoveLabel => UiTextFormatter.Format(UiText.RemoveTagFormat, Label);
    }
}
