using System.Collections.Specialized;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Native.Shared.Components;
using Native.Core.Features.Profile;
using Native.Core.ViewModels;

namespace Native.Features.Profile;

public partial class UserProfilePage : UserControl
{
    private ProfileViewModel? _viewModel;
    private bool _showAllSongs;

    public UserProfilePage()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => BindViewModel();
        SizeChanged += (_, eventArgs) => UpdateResponsiveLayout(eventArgs.NewSize.Width);
        CreatedSongsList.LayoutUpdated += (_, _) => ApplyCreatedSongSizing(Bounds.Width);
        PlaylistsGallery.LayoutUpdated += (_, _) => ApplyGallerySizing(PlaylistsGallery, Bounds.Width);
        AlbumsGallery.LayoutUpdated += (_, _) => ApplyGallerySizing(AlbumsGallery, Bounds.Width);
        AttachedToVisualTree += (_, _) =>
        {
            BindViewModel();
            UpdateResponsiveLayout(Bounds.Width);
        };
        DetachedFromVisualTree += (_, _) => UnbindViewModel();
    }

    private void BindViewModel()
    {
        UnbindViewModel();
        _viewModel = DataContext as ProfileViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.ProfilePlaylists.CollectionChanged += OnProfileCollectionsChanged;
            _viewModel.ProfileTracks.CollectionChanged += OnProfileTracksChanged;
            _viewModel.ProfileAlbums.CollectionChanged += OnProfileCollectionsChanged;
        }
        UpdateProfileContent();
    }

    private void UnbindViewModel()
    {
        if (_viewModel is null) return;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.ProfilePlaylists.CollectionChanged -= OnProfileCollectionsChanged;
        _viewModel.ProfileTracks.CollectionChanged -= OnProfileTracksChanged;
        _viewModel.ProfileAlbums.CollectionChanged -= OnProfileCollectionsChanged;
        _viewModel = null;
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName is nameof(ProfileViewModel.ProfileUser) or nameof(ProfileViewModel.IsFollowingProfile))
            UpdateProfileContent();
    }

    private void OnProfileCollectionsChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) => UpdateProfileContent();
    private void OnProfileTracksChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) => UpdateProfileContent();

    private void UpdateProfileContent()
    {
        if (_viewModel?.ProfileUser is not { } profile)
        {
            ProfileHeader.IsVisible = false;
            EmptyProfile.IsVisible = false;
            PlaylistsSection.IsVisible = false;
            CreatedSongsSection.IsVisible = false;
            AlbumsSection.IsVisible = false;
            return;
        }

        ProfileHeader.IsVisible = true;
        var emptyVisitor = !_viewModel.IsOwnProfile &&
                           _viewModel.ProfileTracks.Count == 0 &&
                           _viewModel.ProfileAlbums.Count == 0 &&
                           _viewModel.ProfilePlaylists.Count == 0;
        EmptyProfile.IsVisible = emptyVisitor && !_showAllSongs;
        AllSongsNavigation.IsVisible = _showAllSongs;
        ProfileHeader.IsVisible = !_showAllSongs;
        PlaylistsSection.IsVisible = !emptyVisitor && !_showAllSongs;
        CreatedSongsSection.IsVisible = !emptyVisitor || _showAllSongs;
        AlbumsSection.IsVisible = !emptyVisitor && !_showAllSongs;
        CreatedSongsHeading.IsVisible = !_showAllSongs;
        CreatedSongsHeadingRow.IsVisible = !_showAllSongs;
        SeeAllSongsButton.IsVisible = !_showAllSongs;
        AllSongsCount.Text = $"{_viewModel.ProfileTracks.Count} {(_viewModel.ProfileTracks.Count == 1 ? "song" : "songs")}";
        ProfileCounts.Text = $"{profile.FollowersCount.ToString("N0", CultureInfo.GetCultureInfo("en-US"))} followers · {profile.FollowingCount.ToString("N0", CultureInfo.GetCultureInfo("en-US"))} following";
        FollowButton.Content = _viewModel.IsFollowingProfile ? "Unfollow" : "Follow";
        FollowButton.IsVisible = !_viewModel.IsOwnProfile;
        EmptyStateContent.ActionLabel = _viewModel.IsFollowingProfile ? "Dejar de seguir" : "Seguir";
        EmptyStateContent.ActionCommand = _viewModel.ToggleFollowCommand;
        var initials = string.Join(string.Empty, profile.Name.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(part => part[..1])).ToUpperInvariant();
        InitialsText.Text = initials;
        UpdateResponsiveLayout(Bounds.Width);
    }

    private void OnSeeAllSongsClickeded(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        _showAllSongs = true;
        UpdateProfileContent();
        ProfileScroll.Offset = new Vector(0, 0);
    }

    private void OnBackToProfileClickeded(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        _showAllSongs = false;
        UpdateProfileContent();
        ProfileScroll.Offset = new Vector(0, 0);
    }

    private void UpdateResponsiveLayout(double width)
    {
        var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
        var isCompact = applicationWidth <= 1024;
        PageContent.Spacing = isCompact && !_showAllSongs ? 24 : 16;
        PageContent.Margin = isCompact ? new Thickness(24, 16, 24, 24) : new Thickness(24);
        Avatar.Width = isCompact ? 64 : 148;
        Avatar.Height = isCompact ? 64 : 148;
        Avatar.CornerRadius = new CornerRadius(isCompact ? 32 : 74);
        InitialsText.Classes.Remove("compact");
        if (isCompact) InitialsText.Classes.Add("compact");
        DesktopName.IsVisible = !isCompact;
        CompactName.IsVisible = isCompact;
        IdentityGrid.ColumnDefinitions[0].Width = new GridLength(isCompact ? 64 : 148);
        IdentityGrid.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
        IdentityGrid.ColumnDefinitions[2].Width = new GridLength(isCompact ? 0 : 120);
        IdentityGrid.ColumnSpacing = isCompact ? 16 : 24;
        ProfileHeader.Padding = new Thickness(isCompact ? 16 : 24);
        ProfileHeader.MinHeight = isCompact ? (_viewModel?.IsOwnProfile == true ? 112 : 176) : 196;
        ProfileCounts.FontSize = isCompact ? 12 : 16;
        ProfileCounts.LineHeight = isCompact ? 16 : 21;
        IdentityDetails.Spacing = isCompact ? 4 : 8;
        if (isCompact)
        {
            IdentityGrid.RowDefinitions[0].Height = GridLength.Auto;
            IdentityGrid.RowDefinitions[1].Height = GridLength.Auto;
            Grid.SetRow(FollowButton, 1);
            Grid.SetColumn(FollowButton, 0);
            Grid.SetColumnSpan(FollowButton, 2);
            FollowButton.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            FollowButton.MinHeight = 48;
            EmptyProfile.MinHeight = 388;
            EmptyStateContent.IconKind = "LibraryActive";
        }
        else
        {
            IdentityGrid.RowDefinitions[0].Height = new GridLength(1, GridUnitType.Star);
            IdentityGrid.RowDefinitions[1].Height = new GridLength(0);
            Grid.SetRow(FollowButton, 0);
            Grid.SetColumn(FollowButton, 2);
            Grid.SetColumnSpan(FollowButton, 1);
            FollowButton.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
            FollowButton.MinHeight = 40;
            EmptyProfile.MinHeight = 637;
            EmptyStateContent.IconKind = "SearchOutlined";
        }

        ApplyGallerySizing(PlaylistsGallery, width);
        ApplyGallerySizing(AlbumsGallery, width);
        ApplyCreatedSongSizing(width);
    }

    private void ApplyCreatedSongSizing(double width)
    {
        if (CreatedSongsList.ItemsPanelRoot is null) return;
        var songApplicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
        var compactSongs = songApplicationWidth <= 1024;
        var itemSpacing = compactSongs && _showAllSongs ? 8 : 16;
        CreatedSongsList.Margin = new Thickness(0, 0, compactSongs ? 0 : -16, -itemSpacing);
        if (CreatedSongsList.ItemsPanelRoot is Avalonia.Controls.Primitives.UniformGrid songGrid)
            songGrid.Columns = compactSongs ? 1 : 4;
        foreach (var songCard in CreatedSongsList.GetVisualDescendants().OfType<Button>()
                     .Where(button => button.Classes.Contains("created-song-card")))
        {
            var index = songCard.DataContext is TrackViewModel track ? _viewModel?.ProfileTracks.IndexOf(track) ?? -1 : -1;
            songCard.IsVisible = _showAllSongs || (compactSongs ? index == 0 : index >= 0 && index < 4);
            var compactAllSongs = compactSongs && _showAllSongs;
            var rowHeight = compactAllSongs ? 56 : compactSongs ? 72 : 88;
            var coverSize = compactAllSongs ? 32 : compactSongs ? 48 : 64;
            var padding = compactAllSongs ? new Thickness(4, 8) : new Thickness(12);
            var gap = 12;
            if (songCard.Height != rowHeight) songCard.Height = rowHeight;
            if (songCard.MinHeight != rowHeight) songCard.MinHeight = rowHeight;
            if (songCard.Padding != padding) songCard.Padding = padding;
            var margin = new Thickness(0, 0, compactSongs ? 0 : 16, itemSpacing);
            if (songCard.Margin != margin) songCard.Margin = margin;
            if (songCard.GetVisualDescendants().OfType<Grid>().FirstOrDefault(grid => grid.Classes.Contains("created-song-content")) is { } content)
            {
                if (content.ColumnDefinitions[0].Width.Value != coverSize)
                    content.ColumnDefinitions[0].Width = new GridLength(coverSize);
                if (content.ColumnSpacing != gap) content.ColumnSpacing = gap;
            }
            if (songCard.GetVisualDescendants().OfType<Border>().FirstOrDefault(border => border.Classes.Contains("created-song-cover")) is { } cover)
            {
                if (cover.Width != coverSize) cover.Width = coverSize;
                if (cover.Height != coverSize) cover.Height = coverSize;
                foreach (var artwork in cover.GetVisualDescendants().OfType<ArtworkImage>())
                {
                    if (artwork.Width != coverSize) artwork.Width = coverSize;
                    if (artwork.Height != coverSize) artwork.Height = coverSize;
                }
            }
            foreach (var subtitle in songCard.GetVisualDescendants().OfType<TextBlock>()
                         .Where(text => text.Classes.Contains("page-subtitle")))
            {
                subtitle.FontSize = 13;
                subtitle.LineHeight = 17;
            }
        }
    }

    private void ApplyGallerySizing(ItemsControl gallery, double width)
    {
        var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
        var isTablet = applicationWidth is > 767 and <= 1024;
        var isPhone = applicationWidth <= 767;
        var availableWidth = PageContent.Bounds.Width > 0 ? PageContent.Bounds.Width : width;
        var minimumCardWidth = isTablet ? 220 : 205;
        var columnCount = Math.Max(1, (int)Math.Floor((availableWidth + 16) / (minimumCardWidth + 16)));
        var cards = gallery.GetVisualDescendants().OfType<Button>()
            .Where(button => button.Classes.Contains("profile-card")).ToArray();
        var cardIndex = 0;

        foreach (var card in cards)
        {
            var isCompact = isTablet || isPhone;
            card.Classes.Set("compact", isCompact);
            card.Width = isTablet
                ? (availableWidth - ((columnCount - 1) * 16)) / columnCount
                : isPhone ? Math.Max(0, availableWidth) : 205;
            var isLastColumn = cardIndex % columnCount == columnCount - 1;
            card.Margin = isTablet
                ? new Thickness(0, 0, isLastColumn ? 0 : 16, 16)
                : isPhone ? new Thickness(0, 0, 0, 16)
                : new Thickness(0, 0, isLastColumn ? 0 : 16, 16);
            card.Height = isTablet ? 88 : isPhone ? 72 : double.NaN;
            card.MinHeight = isTablet ? 88 : isPhone ? 72 : 282;
            cardIndex++;
            foreach (var subtitle in card.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Classes.Contains("page-subtitle")))
            {
                subtitle.FontSize = 11;
                subtitle.LineHeight = 16;
            }
            foreach (var grid in card.GetVisualDescendants().OfType<StackPanel>()
                         .Where(panel => panel.Classes.Contains("profile-card-content")))
                grid.Orientation = isCompact ? Avalonia.Layout.Orientation.Horizontal : Avalonia.Layout.Orientation.Vertical;
            var coverSize = isTablet ? 64 : isPhone ? 48 : 185;
            var cardHorizontalPadding = isCompact ? 24 : 20;
            var detailsMaxWidth = isCompact
                ? Math.Max(0, card.Width - cardHorizontalPadding - coverSize - 8)
                : Math.Max(0, card.Width - cardHorizontalPadding);
            foreach (var details in card.GetVisualDescendants().OfType<StackPanel>()
                         .Where(panel => panel.Classes.Contains("profile-card-details")))
                details.MaxWidth = detailsMaxWidth;
            foreach (var cover in card.GetVisualDescendants().OfType<Border>()
                         .Where(border => border.Classes.Contains("profile-card-cover")))
            {
                cover.Width = coverSize;
                cover.Height = coverSize;
                foreach (var artwork in cover.GetVisualDescendants().OfType<ArtworkImage>())
                {
                    artwork.Width = coverSize;
                    artwork.Height = coverSize;
                }
            }
        }
    }
}
