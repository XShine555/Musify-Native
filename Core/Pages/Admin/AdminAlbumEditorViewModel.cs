using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Models.Admin;

namespace Musify.Native.Core.Pages.Admin
{
    // The WebApp album editor. The design has no release year field, so a change keeps the current one.
    public sealed partial class AdminAlbumEditorViewModel : ObservableObject
    {
        public AdminAlbumEditorViewModel(AdminAlbumRow album, AdminCollectionSongsViewModel songs)
        {
            Album = album;
            Songs = songs;
            Contributors = [new AdminTag(album.Album.OwnerUserId, album.Owner, IsRemovable: false)];
            Title = album.Title;
            Description = album.Album.Description ?? string.Empty;
            songs.PropertyChanged += OnSongsChanged;
        }

        public AdminAlbumRow Album { get; }

        public AdminCollectionSongsViewModel Songs { get; }

        public IReadOnlyList<AdminTag> Contributors { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        public partial string Title { get; set; }

        [ObservableProperty]
        public partial string Description { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        public partial string Reason { get; set; } = string.Empty;

        public bool CanSave => Title.Trim().Length > 0 && Reason.Trim().Length > 0 && Songs.TrackIds != null;

        public AdminChangeAlbumRequest ToRequest()
        {
            var trackIds = Songs.TrackIds
                ?? throw new InvalidOperationException("The album songs are not loaded.");
            var description = Description.Trim();

            return new AdminChangeAlbumRequest(
                Album.Album.OwnerUserId,
                Title.Trim(),
                description.Length == 0 ? null : description,
                Album.Album.ReleaseYear,
                trackIds,
                Reason.Trim());
        }

        public void Open() => Songs.Open();

        public void Close() => Songs.Close();

        void OnSongsChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(AdminCollectionSongsViewModel.SongsState))
                OnPropertyChanged(nameof(CanSave));
        }
    }
}
