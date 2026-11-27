using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;

namespace Musify.Native.Core.Pages.Admin
{
    // The WebApp song editor. The administration API changes the title; genres are sent back unchanged.
    public sealed partial class AdminSongEditorViewModel : ObservableObject
    {
        static readonly CompositeFormat _ownerLine = CompositeFormat.Parse(UiText.OriginalUploaderFormat);

        public AdminSongEditorViewModel(AdminSongRow song)
        {
            Song = song;
            Title = song.Title;
            OwnerLine = string.Format(CultureInfo.InvariantCulture, _ownerLine, song.Owner);
        }

        public AdminSongRow Song { get; }

        public string OwnerLine { get; }

        public IReadOnlyList<string> Contributors => Song.Contributors;

        public IReadOnlyList<string> Genres => Song.Genres;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        public partial string Title { get; set; }

        // The API has no explicit-content flag on administration songs yet, so the switch starts off as in the WebApp.
        [ObservableProperty]
        public partial bool IsExplicit { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        public partial string Reason { get; set; } = string.Empty;

        public bool CanSave => Title.Trim().Length > 0 && Reason.Trim().Length > 0;

        public AdminChangeTrackRequest ToRequest() => new AdminChangeTrackRequest(Title.Trim(), Song.Genres, Reason.Trim());
    }
}
