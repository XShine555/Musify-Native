using Native.Shared.Components;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Input;
using Native.Core.Models;
using Native.Core.Features.Library;
using Native.Core.ViewModels;

namespace Native.Pages;

public partial class CollectionDetailPage : UserControl
{
    private LibraryViewModel? _viewModel;
    private CollectionViewModel? _collection;
    private Guid? _playlistPendingDelete;
    private bool _suppressTitleBlur;
    private bool _suppressDescriptionBlur;
    public ObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

    public CollectionDetailPage()
    {
        InitializeComponent();
        TrackList.ItemsSource = DisplayedTracks;
        TrackList.LayoutUpdated += (_, _) => UpdateTrackLayout();
        TrackSearch.TextChanged += (_, _) => RefreshTracks();
        DataContextChanged += (_, _) => BindViewModel();
        SizeChanged += (_, eventArgs) => UpdateResponsiveLayout(eventArgs.NewSize.Width);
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
        _viewModel = (DataContext as MusifyViewModel)?.Library;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            BindCollection(_viewModel.SelectedCollection);
        }
        RefreshTracks();
    }

    private void UnbindViewModel()
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        BindCollection(null);
        _viewModel = null;
    }

    private void BindCollection(CollectionViewModel? collection)
    {
        if (_collection is not null) _collection.Tracks.CollectionChanged -= OnTracksChanged;
        _collection = collection;
        if (_collection is not null) _collection.Tracks.CollectionChanged += OnTracksChanged;
        RefreshCollectionMetadata();
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(LibraryViewModel.SelectedCollection))
        {
            BindCollection(_viewModel?.SelectedCollection);
            RefreshTracks();
        }
    }

    private void OnTracksChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs)
    {
        RefreshCollectionMetadata();
        RefreshTracks();
    }

    private void RefreshCollectionMetadata()
    {
        if (_collection is null)
        {
            TrackCountText.Text = string.Empty;
            DurationText.Text = string.Empty;
            return;
        }

        var count = _collection.TrackCount ?? _collection.Tracks.Count;
        CollectionDescription.Text = string.IsNullOrWhiteSpace(_collection.Subtitle) && _collection.IsPlaylist ? "Add a description" : _collection.Subtitle;
        TitleDisplay.Text = _collection.Title;
        SetTitleCompact((this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width) <= 1024);
        CollectionDescription.IsVisible = (_collection.IsPlaylist || !string.IsNullOrWhiteSpace(_collection.Subtitle)) && !TitleEditor.IsVisible;
        TrackCountText.Text = $"{count} {(count == 1 ? "song" : "songs")}";
        var totalSeconds = _collection.Tracks.Sum(track => track.Track.Duration);
        var duration = TimeSpan.FromSeconds(Math.Max(0, totalSeconds));
        DurationText.Text = $"{(int)duration.TotalMinutes} min {duration.Seconds:00} s";
    }

    private void RefreshTracks()
    {
        DisplayedTracks.Clear();
        if (_collection is not null)
        {
            var query = (TrackSearch.Text ?? string.Empty).Trim();
            foreach (var track in _collection.Tracks.Where(track => string.IsNullOrEmpty(query) ||
                         ($"{track.Title} {track.ArtistName}").Contains(query, StringComparison.OrdinalIgnoreCase)))
            {
                track.RowNumber = DisplayedTracks.Count + 1;
                DisplayedTracks.Add(track);
            }
        }

        var hasTracks = _collection?.Tracks.Count > 0;
        CollectionControls.IsVisible = _collection is not null;
        CollectionPlayButton.IsVisible = hasTracks;
        CollectionSearch.IsVisible = hasTracks;
        TrackListPanel.IsVisible = hasTracks;
        EmptyArea.IsVisible = _collection is not null && !hasTracks;
    }

    private void UpdateResponsiveLayout(double width)
    {
        var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
        var isCompact = applicationWidth <= 1024;
        var sectionSpacing = isCompact ? 12 : 16;
        CollectionControls.Margin = new Thickness(0, 0, 0, sectionSpacing);
        AddSongsPanel.Margin = new Thickness(0, sectionSpacing, 0, 0);
        PageContent.Margin = isCompact ? new Thickness(24, 16, 24, 24) : new Thickness(24, 32, 24, 24);
        PageContent.MinHeight = Math.Max(0, Bounds.Height - PageContent.Margin.Top - PageContent.Margin.Bottom);
        CoverPanel.Width = isCompact ? 96 : 208;
        CoverPanel.Height = isCompact ? 96 : 208;
        foreach (var cover in new[] { PlaylistCover, AlbumCover, MixCover })
        {
            cover.Width = isCompact ? 96 : 208;
            cover.Height = isCompact ? 96 : 208;
        }
        CollectionHeader.ColumnDefinitions[0].Width = new GridLength(isCompact ? 96 : 208);
        CollectionHeader.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
        CollectionHeader.ColumnDefinitions[2].Width = new GridLength(0);
        CollectionHeader.ColumnSpacing = isCompact ? 16 : 32;
        CollectionHeader.MinHeight = isCompact ? 96 : 208;
        CollectionHeader.Margin = isCompact ? new Thickness(8, 8, 8, sectionSpacing) : new Thickness(0, 0, 0, sectionSpacing);
        CollectionDetails.Spacing = isCompact ? 8 : 12;
        MetadataPanel.Spacing = isCompact ? 0 : 24;
        TrackCountText.FontSize = VisibilityText.FontSize = isCompact ? 14 : 16;
        DurationText.IsVisible = !isCompact;
        VisibilityText.Text = (isCompact ? "· " : string.Empty) + _collection?.Playlist?.Visibility;
        SetTitleCompact(isCompact);
        TitleDisplay.IsVisible = !TitleEditor.IsVisible;
        CollectionDescription.IsVisible = !isCompact && (_collection?.IsPlaylist == true || !string.IsNullOrWhiteSpace(_collection?.Subtitle)) && !DescriptionEditor.IsVisible;
        CollectionControls.ColumnSpacing = isCompact ? 0 : 16;
        EditCollectionButton.Width = EditCollectionButton.Height = isCompact ? 48 : 40;
        DeleteCollectionButton.Height = isCompact ? 48 : 40;
        if (isCompact)
        {
            CollectionControls.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            CollectionControls.ColumnDefinitions[1].Width = new GridLength(0);
            CollectionControls.RowDefinitions[0].Height = new GridLength(48);
            CollectionControls.RowDefinitions[1].Height = new GridLength(CollectionSearch.IsVisible ? 48 : 0);
            CollectionControls.RowSpacing = CollectionSearch.IsVisible ? 12 : 0;
            Grid.SetColumn(CollectionSearch, 0);
            Grid.SetRow(CollectionSearch, 1);
        }
        else
        {
            CollectionControls.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            CollectionControls.ColumnDefinitions[1].Width = new GridLength(420);
            CollectionControls.RowDefinitions[0].Height = new GridLength(56);
            CollectionControls.RowDefinitions[1].Height = new GridLength(0);
            CollectionControls.RowSpacing = 0;
            Grid.SetColumn(CollectionSearch, 1);
            Grid.SetRow(CollectionSearch, 0);
        }
        CollectionSearch.Height = isCompact ? 48 : 44;
        CollectionSearch.Classes.Set("compact", isCompact);
        UpdateTrackLayout();
    }

    private void UpdateTrackLayout()
    {
        var compact = (this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width) <= 1024;
        TrackListPanel.Classes.Set("compact", compact);
        TrackListPanel.Padding = compact ? new Thickness(16, 0, 16, 16) : new Thickness(12, 12, 12, 24);
        TableHeader.IsVisible = !compact;
        TableLayout.RowDefinitions[0].Height = new GridLength(compact ? 0 : 56);
        foreach (var row in TrackList.GetVisualDescendants().OfType<SongTableRow>())
            row.IsCompact = compact;
    }

    private void OnAddSongsRequested(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        if (_viewModel?.CanManageSelectedCollection != true) return;
        AddSongsPanel.IsVisible = true;
        AddSongsPanel.IsExpanded = true;
        AddSongsPanel.BringIntoView();
    }

    private bool CanEditMetadata => _viewModel?.CanManageSelectedCollection == true && _viewModel.IsLoading == false && _collection?.Playlist is { };

    private void SetTitleCompact(bool compact)
    {
        TitleDisplay.Classes.Set("collection-title", !compact);
        TitleDisplay.Classes.Set("collection-title-compact", compact);
    }

    private void OnTitleDoubleTapped(object? sender, TappedEventArgs eventArgs)
    {
        BeginTitleEdit();
    }

    private void OnTitleKeyDown(object? sender, KeyEventArgs eventArgs)
    {
        if (eventArgs.Key is not (Key.Enter or Key.Space) || !CanEditMetadata) return;
        eventArgs.Handled = true;
        BeginTitleEdit();
    }

    private void OnDescriptionDoubleTapped(object? sender, TappedEventArgs eventArgs)
    {
        BeginDescriptionEdit();
    }

    private void OnDescriptionKeyDown(object? sender, KeyEventArgs eventArgs)
    {
        if (eventArgs.Key is not (Key.Enter or Key.Space) || !CanEditMetadata) return;
        eventArgs.Handled = true;
        BeginDescriptionEdit();
    }

    private void BeginTitleEdit()
    {
        if (!CanEditMetadata) return;
        MetadataValidation.IsVisible = false;
        TitleEditor.Text = _collection!.Playlist!.Name;
        TitleDisplay.IsVisible = false;
        TitleEditor.IsVisible = true;
        TitleEditor.Focus();
        TitleEditor.SelectAll();
    }

    private void BeginDescriptionEdit()
    {
        if (!CanEditMetadata) return;
        MetadataValidation.IsVisible = false;
        DescriptionEditor.Text = _collection!.Playlist!.Description ?? string.Empty;
        CollectionDescription.IsVisible = false;
        DescriptionEditor.IsVisible = true;
        DescriptionEditor.Focus();
    }

    private async void OnTitleLostFocus(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        if (_suppressTitleBlur) { _suppressTitleBlur = false; return; }
        await SaveInlineMetadataAsync(isTitle: true);
    }

    private async void OnDescriptionLostFocus(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        if (_suppressDescriptionBlur) { _suppressDescriptionBlur = false; return; }
        await SaveInlineMetadataAsync(isTitle: false);
    }

    private async void OnTitleEditorKeyDown(object? sender, KeyEventArgs eventArgs)
    {
        if (eventArgs.Key == Key.Enter) { eventArgs.Handled = true; await SaveInlineMetadataAsync(isTitle: true); }
        else if (eventArgs.Key == Key.Escape) { eventArgs.Handled = true; _suppressTitleBlur = true; TitleEditor.IsVisible = false; TitleDisplay.IsVisible = true; TitleDisplay.Focus(); }
    }

    private void OnDescriptionEditorKeyDown(object? sender, KeyEventArgs eventArgs)
    {
        if (eventArgs.Key == Key.Escape) { eventArgs.Handled = true; _suppressDescriptionBlur = true; DescriptionEditor.IsVisible = false; CollectionDescription.IsVisible = !string.IsNullOrWhiteSpace(_collection?.Playlist?.Description) || CanEditMetadata; CollectionDescription.Focus(); }
    }

    private async Task SaveInlineMetadataAsync(bool isTitle)
    {
        if (!CanEditMetadata || _collection?.Playlist is not { } playlist || _viewModel is null) return;
        var viewModel = _viewModel;
        var value = isTitle ? TitleEditor.Text ?? string.Empty : DescriptionEditor.Text ?? string.Empty;
        var original = isTitle ? playlist.Name : playlist.Description ?? string.Empty;
        if (string.Equals(value, original, StringComparison.Ordinal))
        {
            CloseInlineEditor(isTitle);
            return;
        }

        var validation = isTitle && (string.IsNullOrWhiteSpace(value) || value.Trim().Length > 50)
            ? "Enter a playlist name of up to 50 characters."
            : !isTitle && value.Length > 256 ? "Keep the description within 256 characters."
            : !isTitle && !string.IsNullOrWhiteSpace(playlist.Description) && string.IsNullOrWhiteSpace(value)
                ? "The API cannot clear an existing description yet." : string.Empty;
        MetadataValidation.Text = validation;
        MetadataValidation.IsVisible = validation.Length > 0;
        if (validation.Length > 0) return;

        await viewModel.UpdatePlaylistAsync(playlist.Id, new PlaylistUpdateRequest(
            isTitle ? value : null, isTitle ? null : value, null, null));
        if (!ReferenceEquals(_viewModel, viewModel)) return;
        if (viewModel.HasError)
        {
            if (isTitle) { TitleEditor.IsVisible = true; TitleDisplay.IsVisible = false; TitleEditor.Focus(); }
            else { DescriptionEditor.IsVisible = true; CollectionDescription.IsVisible = false; DescriptionEditor.Focus(); }
            return;
        }
        CloseInlineEditor(isTitle);
    }

    private void CloseInlineEditor(bool isTitle)
    {
        if (isTitle) { TitleEditor.IsVisible = false; TitleDisplay.IsVisible = true; TitleDisplay.Focus(); }
        else
        {
            DescriptionEditor.IsVisible = false;
            CollectionDescription.Text = string.IsNullOrWhiteSpace(DescriptionEditor.Text) ? "Add a description" : DescriptionEditor.Text;
            CollectionDescription.IsVisible = !string.IsNullOrWhiteSpace(_collection?.Playlist?.Description) || CanEditMetadata;
        }
    }

    private void OnDeletePlaylistClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        if (_viewModel?.CanManageSelectedCollection != true || _collection?.Playlist is not { } playlist) return;
        _playlistPendingDelete = playlist.Id;
        PlaylistDeletion.Message = $"Delete playlist ‘{playlist.Name}’ permanently?";
        PlaylistDeletion.IsOpen = true;
    }

    private async void OnDeletePlaylistConfirmed(object? sender, EventArgs eventArgs)
    {
        if (_playlistPendingDelete is not { } playlistId || _viewModel is null) return;
        _playlistPendingDelete = null;
        await _viewModel.DeletePlaylistAsync(playlistId);
    }
}
