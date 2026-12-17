using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Pages.Admin.Editing;
using Musify.Native.Core.Pages.Admin.Users;

namespace Musify.Native.Core.Pages.Admin.Playlists
{
    // The WebApp playlist editor. A change sends every editable field, the songs included.
    public sealed partial class AdminPlaylistEditorViewModel : ObservableObject
    {
        public AdminPlaylistEditorViewModel(
            AdminPlaylistRow playlist,
            AdminUserPickerViewModel owner,
            AdminCollectionSongsViewModel songs)
        {
            Playlist = playlist;
            Owner = owner;
            Songs = songs;
            Name = playlist.Name;
            Description = playlist.Playlist.Description ?? string.Empty;
            IsPublic = playlist.Playlist.Visibility == PlaylistVisibility.Public;
            owner.Select(new AdminUserOption(playlist.Playlist.OwnerUserId, playlist.Owner));
            owner.SelectionChanged += (_, _) => OnPropertyChanged(nameof(CanSave));
            songs.PropertyChanged += OnSongsChanged;
            CoAuthorTags = BuildCoAuthorTags();
        }

        readonly List<string> _removedCoAuthorIds = [];

        public AdminPlaylistRow Playlist { get; }

        // Co-authors taken off here are removed with the recorded reason when the change is saved.
        [ObservableProperty]
        public partial IReadOnlyList<AdminTag> CoAuthorTags { get; private set; } = [];

        public bool HasCoAuthors => Playlist.Playlist.CoAuthors.Count > 0;

        public IReadOnlyList<string> RemovedCoAuthorIds => _removedCoAuthorIds;

        public AdminUserPickerViewModel Owner { get; }

        public AdminCollectionSongsViewModel Songs { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        public partial string Name { get; set; }

        [ObservableProperty]
        public partial string Description { get; set; }

        [ObservableProperty]
        public partial bool IsPublic { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        public partial string Reason { get; set; } = string.Empty;

        public bool CanSave => Name.Trim().Length > 0
            && Reason.Trim().Length > 0
            && Owner.SelectedUsers.Count == 1
            && Songs.TrackIds != null;

        public AdminChangePlaylistRequest ToRequest()
        {
            var trackIds = Songs.TrackIds
                ?? throw new UserMessageException(UiText.PlaylistSongsNotLoaded);
            var owner = Owner.SelectedUsers.Single();
            var description = Description.Trim();

            return new AdminChangePlaylistRequest(
                owner.UserId,
                Name.Trim(),
                description.Length == 0 ? null : description,
                IsPublic ? PlaylistVisibility.Public : PlaylistVisibility.Private,
                trackIds,
                Reason.Trim());
        }

        public void Open()
        {
            Owner.Activate();
            Songs.Open();
        }

        public void Close()
        {
            Owner.Deactivate();
            Songs.Close();
        }

        [RelayCommand]
        void RemoveCoAuthor(string? userId)
        {
            if (userId == null || _removedCoAuthorIds.Contains(userId))
                return;

            _removedCoAuthorIds.Add(userId);
            CoAuthorTags = BuildCoAuthorTags();
        }

        IReadOnlyList<AdminTag> BuildCoAuthorTags() =>
            Playlist.Playlist.CoAuthors
                .Where(coAuthor => !_removedCoAuthorIds.Contains(coAuthor.UserId))
                .Select(coAuthor => new AdminTag(coAuthor.UserId, coAuthor.Name, IsRemovable: true))
                .ToArray();

        void OnSongsChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(AdminCollectionSongsViewModel.SongsState))
                OnPropertyChanged(nameof(CanSave));
        }
    }
}
