using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Pages.Admin
{
    // The WebApp song editor. A change sends the title and genres; co-authors taken off are removed first.
    public sealed partial class AdminSongEditorViewModel : ObservableObject
    {
        static readonly CompositeFormat _ownerLine = CompositeFormat.Parse(UiText.OriginalUploaderFormat);

        readonly List<string> _removedCoAuthorIds = [];

        public AdminSongEditorViewModel(AdminSongRow song)
        {
            Song = song;
            Title = song.Title;
            Genres = song.Genres;
            OwnerLine = string.Format(CultureInfo.InvariantCulture, _ownerLine, song.Owner);
            ContributorTags = BuildContributorTags();
        }

        public AdminSongRow Song { get; }

        public string OwnerLine { get; }

        [ObservableProperty]
        public partial IReadOnlyList<AdminTag> ContributorTags { get; private set; }

        public IReadOnlyList<string> RemovedCoAuthorIds => _removedCoAuthorIds;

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

        public bool CanSave => Title.Trim().Length > 0 && Reason.Trim().Length > 0 && Genres.Count > 0;

        public AdminChangeTrackRequest ToRequest() => new AdminChangeTrackRequest(
            Song.Track.OwnerUserId,
            Title.Trim(),
            Genres,
            Reason.Trim());

        [RelayCommand]
        void RemoveCoAuthor(string? userId)
        {
            if (userId == null || _removedCoAuthorIds.Contains(userId))
                return;

            _removedCoAuthorIds.Add(userId);
            ContributorTags = BuildContributorTags();
        }

        // The owner stays; each co-author can be taken off and is removed when the change is saved.
        IReadOnlyList<AdminTag> BuildContributorTags() =>
        [
            new AdminTag(Song.Track.OwnerUserId, Song.Owner, IsRemovable: false),
            .. Song.Track.CoAuthors
                .Where(coAuthor => !_removedCoAuthorIds.Contains(coAuthor.UserId))
                .Select(coAuthor => new AdminTag(coAuthor.UserId, coAuthor.Name, IsRemovable: true))
        ];
    }
}
