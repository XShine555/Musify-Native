using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Pages.Profile
{
    public sealed partial class UserProfilePageViewModel : ObservableObject, IPageSubtitle
    {
        readonly ViewedProfileViewModel _profile;

        bool _isActive;

        bool _showAllSongs;

        public UserProfilePageViewModel(ViewedProfileViewModel profile)
        {
            _profile = profile;
            ShowAllSongsCommand = new AsyncRelayCommand(ShowAllSongsAsync);
            BackToProfileCommand = new RelayCommand(() => ShowAllSongs = false);
        }

        public event Action? PresentationChanged;

        public IAsyncRelayCommand ShowAllSongsCommand { get; }

        public IRelayCommand BackToProfileCommand { get; }

        public ViewedProfileViewModel Profile => _profile;

        public bool IsPending => _profile.ContentLoad.IsPending && _profile.ProfileUser?.Id != _profile.RequestedUserId;

        public string? Subtitle =>
            ShowAllSongs ? PageSubtitles.ForCreatedSongs(_profile.ProfileUser?.Name ?? string.Empty) : null;

        public bool ShowAllSongs
        {
            get => _showAllSongs;
            set
            {
                if (!SetProperty(ref _showAllSongs, value))
                    return;

                OnPropertyChanged(nameof(Subtitle));
                Refresh();
            }
        }

        [ObservableProperty]
        public partial bool ProfileHeaderVisible { get; private set; }

        [ObservableProperty]
        public partial bool EmptyProfileVisible { get; private set; }

        [ObservableProperty]
        public partial bool AllSongsNavigationVisible { get; private set; }

        [ObservableProperty]
        public partial bool AllSongsSectionVisible { get; private set; }

        [ObservableProperty]
        public partial bool IsLoadingAllSongs { get; private set; }

        [ObservableProperty]
        public partial bool PlaylistsSectionVisible { get; private set; }

        [ObservableProperty]
        public partial bool CreatedSongsSectionVisible { get; private set; }

        [ObservableProperty]
        public partial bool AlbumsSectionVisible { get; private set; }

        [ObservableProperty]
        public partial bool FollowButtonVisible { get; private set; }

        [ObservableProperty]
        public partial string AllSongsCountText { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string ProfileCountsText { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string FollowersText { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string FollowingText { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string FollowButtonText { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string InitialsText { get; private set; } = string.Empty;

        public void Activate()
        {
            if (_isActive)
                return;

            _isActive = true;
            _profile.PropertyChanged += OnProfilePropertyChanged;
            _profile.ContentLoad.PropertyChanged += OnContentLoadChanged;
            _profile.AllTracksLoad.PropertyChanged += OnContentLoadChanged;
            _profile.ProfileTracks.CollectionChanged += OnCollectionChanged;
            _profile.AllTracks.CollectionChanged += OnCollectionChanged;
            _profile.ProfileAlbums.CollectionChanged += OnCollectionChanged;
            _profile.ProfilePlaylists.CollectionChanged += OnCollectionChanged;

            Refresh();
        }

        public void Deactivate()
        {
            if (!_isActive)
                return;

            _isActive = false;
            _profile.PropertyChanged -= OnProfilePropertyChanged;
            _profile.ContentLoad.PropertyChanged -= OnContentLoadChanged;
            _profile.AllTracksLoad.PropertyChanged -= OnContentLoadChanged;
            _profile.ProfileTracks.CollectionChanged -= OnCollectionChanged;
            _profile.AllTracks.CollectionChanged -= OnCollectionChanged;
            _profile.ProfileAlbums.CollectionChanged -= OnCollectionChanged;
            _profile.ProfilePlaylists.CollectionChanged -= OnCollectionChanged;
        }

        Task ShowAllSongsAsync(CancellationToken cancellationToken)
        {
            ShowAllSongs = true;

            return _profile.LoadAllTracksAsync(cancellationToken);
        }

        void OnProfilePropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(ViewedProfileViewModel.ProfileUser)
                || eventArgs.PropertyName == nameof(ViewedProfileViewModel.IsFollowingProfile))
                Refresh();
        }

        void OnContentLoadChanged(object? sender, PropertyChangedEventArgs eventArgs) => Refresh();

        void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) => Refresh();

        void Refresh()
        {
            var profile = IsPending ? null : _profile.ProfileUser;
            OnPropertyChanged(nameof(IsPending));

            if (profile == null)
            {
                ProfileHeaderVisible = false;
                EmptyProfileVisible = false;
                PlaylistsSectionVisible = false;
                CreatedSongsSectionVisible = false;
                AlbumsSectionVisible = false;
                AllSongsNavigationVisible = false;
                AllSongsSectionVisible = false;
                IsLoadingAllSongs = false;
                return;
            }

            var trackCount = _profile.ProfileTracks.Count;
            var emptyVisitor = !_profile.IsOwnProfile
                && trackCount == 0
                && _profile.ProfileAlbums.Count == 0
                && _profile.ProfilePlaylists.Count == 0;
            var following = _profile.IsFollowingProfile;

            ProfileHeaderVisible = !ShowAllSongs;
            EmptyProfileVisible = emptyVisitor && !ShowAllSongs;
            AllSongsNavigationVisible = ShowAllSongs;
            IsLoadingAllSongs = ShowAllSongs && _profile.AllTracksLoad.IsPending;
            AllSongsSectionVisible = ShowAllSongs && !IsLoadingAllSongs;
            PlaylistsSectionVisible = !emptyVisitor && !ShowAllSongs;
            CreatedSongsSectionVisible = !emptyVisitor && !ShowAllSongs;
            AlbumsSectionVisible = !emptyVisitor && !ShowAllSongs;

            AllSongsCountText = IsLoadingAllSongs
                ? UiText.Songs
                : UiTextFormatter.Count(_profile.AllTracks.Count, UiText.SongCountSingularFormat, UiText.SongCountFormat);
            FollowersText = UiTextFormatter.Format(UiText.FollowersCountFormat, FormatCount(profile.FollowersCount));
            FollowingText = UiTextFormatter.Format(UiText.FollowingCountFormat, FormatCount(profile.FollowingCount));
            ProfileCountsText = UiTextFormatter.Format(UiText.MetadataPairFormat, FollowersText, FollowingText);
            FollowButtonText = following ? UiText.Unfollow : UiText.Follow;
            FollowButtonVisible = !_profile.IsOwnProfile;
            InitialsText = NameInitials.FromName(profile.Name);

            PresentationChanged?.Invoke();
        }

        static string FormatCount(int count) => count.ToString("N0", CultureInfo.GetCultureInfo("en-US"));
    }
}
