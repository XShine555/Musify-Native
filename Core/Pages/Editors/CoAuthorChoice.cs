using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.CoAuthors;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed record CoAuthorChoice(string UserId, string Name, CoAuthorStatus Status)
    {
        public string Label => Status == CoAuthorStatus.Pending
            ? Name + UiText.PendingCoAuthorSuffix
            : Name;

        public bool IsPending => Status == CoAuthorStatus.Pending;

        public string StatusText => IsPending ? UiText.Pending : string.Empty;

        public string RemoveLabel => UiText.RemoveCoAuthorPrefix + Label;
    }
}
