using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Localization;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    // The confirmation an administrator answers before deleting a song, playlist or album.
    public sealed partial class AdminDeletionViewModel : ObservableObject
    {
        static readonly CompositeFormat _title = CompositeFormat.Parse(UiText.AdminDeletionTitleFormat);

        static readonly CompositeFormat _description = CompositeFormat.Parse(UiText.AdminDeletionDescriptionFormat);

        static readonly CompositeFormat _placeholder = CompositeFormat.Parse(UiText.ExplainWhyDeletionFormat);

        public AdminDeletionViewModel(string name, string kindName)
        {
            Title = string.Format(CultureInfo.InvariantCulture, _title, name);
            Description = string.Format(CultureInfo.InvariantCulture, _description, kindName);
            ReasonPlaceholder = string.Format(CultureInfo.InvariantCulture, _placeholder, kindName);
        }

        public string Title { get; }

        public string Description { get; }

        public string ReasonPlaceholder { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasReason))]
        public partial string Reason { get; set; } = string.Empty;

        public bool HasReason => Reason.Trim().Length > 0;
    }
}
