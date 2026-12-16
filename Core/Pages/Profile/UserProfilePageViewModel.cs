using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Musify.Native.Core.Pages.Profile
{
    public sealed class UserProfilePageViewModel : ObservableObject
    {
        readonly ProfileViewModel _profile;

        bool _isActive;

        bool _showAllSongs;

        bool _profileHeaderVisible;

        bool _emptyProfileVisible;

        bool _allSongsNavigationVisible;

        bool _playlistsSectionVisible;

        bool _createdSongsSectionVisible;

        bool _albumsSectionVisible;

        bool _createdSongsHeadingVisible;

        bool _seeAllSongsVisible;

        bool _followButtonVisible;

        string _allSongsCountText = string.Empty;

        string _profileCountsText = string.Empty;

        string _followersText = string.Empty;

        string _followingText = string.Empty;

        string _followButtonText = string.Empty;

        string _emptyActionLabel = string.Empty;

        string _initialsText = string.Empty;

        public UserProfilePageViewModel(ProfileViewModel profile)
        {
            _profile = profile;
            ShowAllSongsCommand = new RelayCommand(() => ShowAllSongs = true);
            BackToProfileCommand = new RelayCommand(() => ShowAllSongs = false);
        }

        public event Action? PresentationChanged;

        public IRelayCommand ShowAllSongsCommand { get; }

        public IRelayCommand BackToProfileCommand { get; }

        public ProfileViewModel Profile => _profile;

        public bool IsPending => _profile.ContentLoad.IsPending && _profile.ProfileUser?.Id != _profile.RequestedUserId;

        public bool ShowAllSongs
        {
            get => _showAllSongs;
            set
            {
                if (SetProperty(ref _showAllSongs, value))
                    Refresh();
            }
        }

        public bool ProfileHeaderVisible
        {
            get => _profileHeaderVisible;
            private set => SetProperty(ref _profileHeaderVisible, value);
        }

        public bool EmptyProfileVisible
        {
            get => _emptyProfileVisible;
            private set => SetProperty(ref _emptyProfileVisible, value);
        }

        public bool AllSongsNavigationVisible
        {
            get => _allSongsNavigationVisible;
            private set => SetProperty(ref _allSongsNavigationVisible, value);
        }

        public bool PlaylistsSectionVisible
        {
            get => _playlistsSectionVisible;
            private set => SetProperty(ref _playlistsSectionVisible, value);
        }

        public bool CreatedSongsSectionVisible
        {
            get => _createdSongsSectionVisible;
            private set => SetProperty(ref _createdSongsSectionVisible, value);
        }

        public bool AlbumsSectionVisible
        {
            get => _albumsSectionVisible;
            private set => SetProperty(ref _albumsSectionVisible, value);
        }

        public bool CreatedSongsHeadingVisible
        {
            get => _createdSongsHeadingVisible;
            private set => SetProperty(ref _createdSongsHeadingVisible, value);
        }

        public bool SeeAllSongsVisible
        {
            get => _seeAllSongsVisible;
            private set => SetProperty(ref _seeAllSongsVisible, value);
        }

        public bool FollowButtonVisible
        {
            get => _followButtonVisible;
            private set => SetProperty(ref _followButtonVisible, value);
        }

        public string AllSongsCountText
        {
            get => _allSongsCountText;
            private set => SetProperty(ref _allSongsCountText, value);
        }

        public string ProfileCountsText
        {
            get => _profileCountsText;
            private set => SetProperty(ref _profileCountsText, value);
        }

        public string FollowersText
        {
            get => _followersText;
            private set => SetProperty(ref _followersText, value);
        }

        public string FollowingText
        {
            get => _followingText;
            private set => SetProperty(ref _followingText, value);
        }

        public string FollowButtonText
        {
            get => _followButtonText;
            private set => SetProperty(ref _followButtonText, value);
        }

        public string EmptyActionLabel
        {
            get => _emptyActionLabel;
            private set => SetProperty(ref _emptyActionLabel, value);
        }

        public string InitialsText
        {
            get => _initialsText;
            private set => SetProperty(ref _initialsText, value);
        }

        public void Activate()
        {
            if (_isActive)
                return;

            _isActive = true;
            _profile.PropertyChanged += OnProfilePropertyChanged;
            _profile.ContentLoad.PropertyChanged += OnContentLoadChanged;
            _profile.ProfileTracks.CollectionChanged += OnCollectionChanged;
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
            _profile.ProfileTracks.CollectionChanged -= OnCollectionChanged;
            _profile.ProfileAlbums.CollectionChanged -= OnCollectionChanged;
            _profile.ProfilePlaylists.CollectionChanged -= OnCollectionChanged;
        }

        void OnProfilePropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(ProfileViewModel.ProfileUser)
                || eventArgs.PropertyName == nameof(ProfileViewModel.IsFollowingProfile))
                Refresh();
        }

        void OnContentLoadChanged(object? sender, PropertyChangedEventArgs eventArgs) => Refresh();

        void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) => Refresh();

        void Refresh()
        {
            // While another profile loads, the previous one is not shown under its skeleton.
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
            PlaylistsSectionVisible = !emptyVisitor && !ShowAllSongs;
            CreatedSongsSectionVisible = !emptyVisitor || ShowAllSongs;
            AlbumsSectionVisible = !emptyVisitor && !ShowAllSongs;
            CreatedSongsHeadingVisible = !ShowAllSongs;
            SeeAllSongsVisible = !ShowAllSongs;

            AllSongsCountText = $"{trackCount} {(trackCount == 1 ? "song" : "songs")}";
            FollowersText = $"{profile.FollowersCount.ToString("N0", CultureInfo.GetCultureInfo("en-US"))} followers";
            FollowingText = $"{profile.FollowingCount.ToString("N0", CultureInfo.GetCultureInfo("en-US"))} following";
            ProfileCountsText = $"{FollowersText} · {FollowingText}";
            FollowButtonText = following ? "Unfollow" : "Follow";
            FollowButtonVisible = !_profile.IsOwnProfile;
            EmptyActionLabel = following ? "Dejar de seguir" : "Seguir";
            InitialsText = string.Join(
                string.Empty,
                profile.Name.Trim()
                    .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                    .Take(2)
                    .Select(part => part[..1])).ToUpperInvariant();

            PresentationChanged?.Invoke();
        }
    }
}
