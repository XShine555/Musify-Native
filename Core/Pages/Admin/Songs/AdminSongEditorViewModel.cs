using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Admin.Editing;
using Musify.Native.Core.Pages.Admin.Users;

namespace Musify.Native.Core.Pages.Admin.Songs
{
    // The WebApp song editor. A change sends the title and genres; co-authors taken off are removed first.
    public sealed partial class AdminSongEditorViewModel : ObservableObject
    {
        public AdminSongEditorViewModel(
            AdminSongRow song,
            AdminUserPickerViewModel author,
            AdminContributorPickerViewModel contributors)
        {
            Contributors = contributors;
            Song = song;
            Author = author;
            author.Select(new AdminUserOption(song.Track.OwnerUserId, song.Owner));
            author.SelectionChanged += (_, _) => OnPropertyChanged(nameof(CanSave));
            Title = song.Title;
            Genres = song.Genres;
        }

        public AdminSongRow Song { get; }

        public AdminUserPickerViewModel Author { get; }

        public AdminContributorPickerViewModel Contributors { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        public partial string Title { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        public partial IReadOnlyList<string> Genres { get; set; }

        // The genres the editor offers, with the pairs the API rejects together; loaded when the editor opens.
        [ObservableProperty]
        public partial IReadOnlyList<AvailableGenre> GenreOptions { get; set; } = [];

        // The API has no explicit-content flag on administration songs yet, so the switch starts off as in the WebApp.
        [ObservableProperty]
        public partial bool IsExplicit { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        public partial string Reason { get; set; } = string.Empty;

        public bool CanSave => Title.Trim().Length > 0
            && Reason.Trim().Length > 0
            && Genres.Count > 0
            && Author.SelectedUsers.Count == 1;

        public AdminChangeTrackRequest ToRequest() => new AdminChangeTrackRequest(
            Author.SelectedUsers.Single().UserId,
            Title.Trim(),
            Genres,
            Reason.Trim());

        public void Open()
        {
            Author.Activate();
            Contributors.Open();
        }

        public void Close()
        {
            Author.Deactivate();
            Contributors.Close();
        }
    }
}
