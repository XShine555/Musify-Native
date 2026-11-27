using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Playlists;

namespace Musify.Native.Core.Pages.Admin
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
        }

        public AdminPlaylistRow Playlist { get; }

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
                ?? throw new InvalidOperationException("The playlist songs are not loaded.");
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

        void OnSongsChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(AdminCollectionSongsViewModel.SongsState))
                OnPropertyChanged(nameof(CanSave));
        }
    }
}
