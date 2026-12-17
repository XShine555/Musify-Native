using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Pages.Admin.Editing;
using Musify.Native.Core.Pages.Admin.Users;

namespace Musify.Native.Core.Pages.Admin.Albums
{
    // The WebApp album editor. The design has no release year field, so a change keeps the current one.
    public sealed partial class AdminAlbumEditorViewModel : ObservableObject
    {
        public AdminAlbumEditorViewModel(
            AdminAlbumRow album,
            AdminUserPickerViewModel author,
            AdminCollectionSongsViewModel songs)
        {
            Album = album;
            Author = author;
            Songs = songs;
            author.Select(new AdminUserOption(album.Album.OwnerUserId, album.Owner));
            author.SelectionChanged += (_, _) => OnPropertyChanged(nameof(CanSave));
            Title = album.Title;
            Description = album.Album.Description ?? string.Empty;
            songs.PropertyChanged += OnSongsChanged;
        }

        public AdminAlbumRow Album { get; }

        public AdminCollectionSongsViewModel Songs { get; }

        public AdminUserPickerViewModel Author { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        public partial string Title { get; set; }

        [ObservableProperty]
        public partial string Description { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        public partial string Reason { get; set; } = string.Empty;

        public bool CanSave => Title.Trim().Length > 0
            && Reason.Trim().Length > 0
            && Author.SelectedUsers.Count == 1
            && Songs.TrackIds != null;

        public AdminChangeAlbumRequest ToRequest()
        {
            var trackIds = Songs.TrackIds
                ?? throw new UserMessageException(UiText.AlbumSongsNotLoaded);
            var description = Description.Trim();

            return new AdminChangeAlbumRequest(
                Author.SelectedUsers.Single().UserId,
                Title.Trim(),
                description.Length == 0 ? null : description,
                Album.Album.ReleaseYear,
                trackIds,
                Reason.Trim());
        }

        public void Open()
        {
            Author.Activate();
            Songs.Open();
        }

        public void Close()
        {
            Author.Deactivate();
            Songs.Close();
        }

        void OnSongsChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(AdminCollectionSongsViewModel.SongsState))
                OnPropertyChanged(nameof(CanSave));
        }
    }
}
