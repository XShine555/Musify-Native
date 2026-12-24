using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Pages.Admin.Editing;
using Musify.Native.Core.Pages.Admin.Users;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Admin.Songs
{
    public sealed partial class AdminSongEditorViewModel : ObservableObject, IAdminEditor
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
            GenreSelection.Select(song.Genres);
            GenreSelection.PropertyChanged += OnGenreSelectionChanged;
        }

        public AdminSongRow Song { get; }

        public AdminUserPickerViewModel Author { get; }

        public AdminContributorPickerViewModel Contributors { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanSave))]
        public partial string Title { get; set; }

        public GenreSelectionViewModel GenreSelection { get; } = new GenreSelectionViewModel();

        public IReadOnlyList<string> Genres
        {
            get => GenreSelection.Selected;
            set => GenreSelection.Select(value);
        }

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

        void OnGenreSelectionChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName != nameof(GenreSelectionViewModel.Selected))
                return;

            OnPropertyChanged(nameof(Genres));
            OnPropertyChanged(nameof(CanSave));
        }
    }
}
