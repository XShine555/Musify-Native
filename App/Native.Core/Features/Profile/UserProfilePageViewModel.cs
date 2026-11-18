using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Native.Core.Features.Profile
{
    /// <summary>
    /// The state of one visit to a user profile: which sections show, the "all songs" mode, and the header text. It is
    /// derived from <see cref="ProfileViewModel"/>, which owns the loaded profile and its collections, and is refreshed
    /// while active.
    /// </summary>
    public sealed class UserProfilePageViewModel : ObservableObject
    {
        private readonly ProfileViewModel _profile;

        private bool _isActive;

        private bool _showAllSongs;

        private bool _profileHeaderVisible;

        private bool _emptyProfileVisible;

        private bool _allSongsNavigationVisible;

        private bool _playlistsSectionVisible;

        private bool _createdSongsSectionVisible;

        private bool _albumsSectionVisible;

        private bool _createdSongsHeadingVisible;

        private bool _seeAllSongsVisible;

        private bool _followButtonVisible;

        private string _allSongsCountText = string.Empty;

        private string _profileCountsText = string.Empty;

        private string _followButtonText = string.Empty;

        private string _emptyActionLabel = string.Empty;

        private string _initialsText = string.Empty;

        public UserProfilePageViewModel(ProfileViewModel profile)
        {
            _profile = profile;
        }

        /// <summary>Raised after the derived state is recomputed for a loaded profile, so the view can re-run its layout.</summary>
        public event Action? PresentationChanged;

        public ProfileViewModel Profile => _profile;

        /// <summary>Whether the page lists every created song instead of the profile overview.</summary>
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

        /// <summary>Starts following the profile's changes. Calling it again while active does nothing.</summary>
        public void Activate()
        {
            if (_isActive)
                return;

            _isActive = true;
            _profile.PropertyChanged += OnProfilePropertyChanged;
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
            _profile.ProfileTracks.CollectionChanged -= OnCollectionChanged;
            _profile.ProfileAlbums.CollectionChanged -= OnCollectionChanged;
            _profile.ProfilePlaylists.CollectionChanged -= OnCollectionChanged;
        }

        private void OnProfilePropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName is nameof(ProfileViewModel.ProfileUser)
                or nameof(ProfileViewModel.IsFollowingProfile))
                Refresh();
        }

        private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) => Refresh();

        private void Refresh()
        {
            if (_profile.ProfileUser is not { } profile)
            {
                ProfileHeaderVisible = false;
                EmptyProfileVisible = false;
                PlaylistsSectionVisible = false;
                CreatedSongsSectionVisible = false;
                AlbumsSectionVisible = false;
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
            ProfileCountsText = $"{profile.FollowersCount.ToString("N0", CultureInfo.GetCultureInfo("en-US"))} followers · "
                + $"{profile.FollowingCount.ToString("N0", CultureInfo.GetCultureInfo("en-US"))} following";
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
