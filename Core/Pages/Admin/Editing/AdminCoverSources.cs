using System.Globalization;
using Musify.Native.Core.Api;

namespace Musify.Native.Core.Pages.Admin.Editing
{
    static class AdminCoverSources
    {
        public static CoverSource Create(Func<CoverSize, Uri> coverUri, DateTime updatedAt)
        {
            var version = updatedAt.Ticks.ToString(CultureInfo.InvariantCulture);
            return new CoverSource(
                Small: $"{coverUri(CoverSize.Small)}&v={version}",
                Medium: $"{coverUri(CoverSize.Medium)}&v={version}",
                Large: $"{coverUri(CoverSize.Large)}&v={version}");
        }
    }
}
