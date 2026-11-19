using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Musify.Native.Core.Features.Collections;
using Musify.Native.Core.Shared;
using Musify.Native.Shared.Components;

namespace Musify.Native.Features.Collections
{
    public partial class CollectionDetailPage : UserControl
    {
        CollectionDetailViewModel? _viewModel;

        bool _suppressTitleBlur;

        bool _suppressDescriptionBlur;

        public CollectionDetailPage()
        {
            InitializeComponent();
            TrackList.LayoutUpdated += (_, _) => UpdateTrackLayout();
            DataContextChanged += (_, _) => BindViewModel();
            SizeChanged += (_, eventArgs) => UpdateResponsiveLayout(eventArgs.NewSize.Width);

            AttachedToVisualTree += (_, _) =>
            {
                BindViewModel();
                UpdateResponsiveLayout(Bounds.Width);
            };

            DetachedFromVisualTree += (_, _) => UnbindViewModel();
        }

        bool CanEditMetadata => _viewModel?.CanEditMetadata == true;

        void BindViewModel()
        {
            UnbindViewModel();
            _viewModel = DataContext as CollectionDetailViewModel;

            if (_viewModel == null)
                return;

            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.Activate();
        }

        void UnbindViewModel()
        {
            if (_viewModel == null)
                return;

            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.Deactivate();
            _viewModel = null;
        }

        void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName != nameof(CollectionDetailViewModel.ShowDescription))
                return;

            SetTitleCompact(
                (this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width) <= 1024);
            CollectionDescription.IsVisible = _viewModel?.ShowDescription == true && !TitleEditor.IsVisible;
        }

        void UpdateResponsiveLayout(double width)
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
            CollectionHeader.Margin = isCompact
                ? new Thickness(8, 8, 8, sectionSpacing)
                : new Thickness(0, 0, 0, sectionSpacing);

            CollectionDetails.Spacing = isCompact ? 8 : 12;
            MetadataPanel.Spacing = isCompact ? 0 : 24;
            TrackCountText.FontSize = VisibilityText.FontSize = isCompact ? 14 : 16;
            DurationText.IsVisible = !isCompact;
            VisibilityText.Text = (isCompact ? "· " : string.Empty) + _viewModel?.Collection?.Playlist?.Visibility;
            SetTitleCompact(isCompact);
            TitleDisplay.IsVisible = !TitleEditor.IsVisible;
            CollectionDescription.IsVisible = !isCompact
                && _viewModel?.ShowDescription == true
                && !DescriptionEditor.IsVisible;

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

        void UpdateTrackLayout()
        {
            var compact =
                (this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width) <= 1024;

            TrackListPanel.Classes.Set("compact", compact);
            TrackListPanel.Padding = compact ? new Thickness(16, 0, 16, 16) : new Thickness(12, 12, 12, 24);
            TableHeader.IsVisible = !compact;
            TableLayout.RowDefinitions[0].Height = new GridLength(compact ? 0 : 56);

            foreach (var row in TrackList.GetVisualDescendants().OfType<SongTableRow>())
                row.IsCompact = compact;
        }

        void OnAddSongsRequested(object? sender, RoutedEventArgs eventArgs)
        {
            if (_viewModel?.Library.CanManageSelectedCollection != true)
                return;

            AddSongsPanel.IsVisible = true;
            AddSongsPanel.IsExpanded = true;
            AddSongsPanel.BringIntoView();
        }

        void SetTitleCompact(bool compact)
        {
            TitleDisplay.Classes.Set("collection-title", !compact);
            TitleDisplay.Classes.Set("collection-title-compact", compact);
        }

        void OnTitleDoubleTapped(object? sender, TappedEventArgs eventArgs) => BeginTitleEdit();

        void OnTitleKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if ((eventArgs.Key != Key.Enter && eventArgs.Key != Key.Space) || !CanEditMetadata)
                return;

            eventArgs.Handled = true;
            BeginTitleEdit();
        }

        void OnDescriptionDoubleTapped(object? sender, TappedEventArgs eventArgs) => BeginDescriptionEdit();

        void OnDescriptionKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if ((eventArgs.Key != Key.Enter && eventArgs.Key != Key.Space) || !CanEditMetadata)
                return;

            eventArgs.Handled = true;
            BeginDescriptionEdit();
        }

        void BeginTitleEdit()
        {
            var draft = _viewModel?.BeginMetadataEdit(CollectionMetadataField.Title);
            if (draft == null)
                return;

            TitleEditor.Text = draft;
            TitleDisplay.IsVisible = false;
            TitleEditor.IsVisible = true;
            TitleEditor.Focus();
            TitleEditor.SelectAll();
        }

        void BeginDescriptionEdit()
        {
            var draft = _viewModel?.BeginMetadataEdit(CollectionMetadataField.Description);
            if (draft == null)
                return;

            DescriptionEditor.Text = draft;
            CollectionDescription.IsVisible = false;
            DescriptionEditor.IsVisible = true;
            DescriptionEditor.Focus();
        }

        void OnTitleLostFocus(object? sender, RoutedEventArgs eventArgs)
        {
            EventTask.RunTraced(nameof(OnTitleLostFocus), SaveTitleOnLostFocusAsync);
        }

        async Task SaveTitleOnLostFocusAsync()
        {
            if (_suppressTitleBlur)
            {
                _suppressTitleBlur = false;
                return;
            }

            await SaveInlineMetadataAsync(CollectionMetadataField.Title);
        }

        void OnDescriptionLostFocus(object? sender, RoutedEventArgs eventArgs)
        {
            EventTask.RunTraced(nameof(OnDescriptionLostFocus), SaveDescriptionOnLostFocusAsync);
        }

        async Task SaveDescriptionOnLostFocusAsync()
        {
            if (_suppressDescriptionBlur)
            {
                _suppressDescriptionBlur = false;
                return;
            }

            await SaveInlineMetadataAsync(CollectionMetadataField.Description);
        }

        void OnTitleEditorKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            EventTask.RunTraced(nameof(OnTitleEditorKeyDown), () => HandleTitleEditorKeyAsync(eventArgs));
        }

        async Task HandleTitleEditorKeyAsync(KeyEventArgs eventArgs)
        {
            if (eventArgs.Key == Key.Enter)
            {
                eventArgs.Handled = true;
                await SaveInlineMetadataAsync(CollectionMetadataField.Title);
            }
            else if (eventArgs.Key == Key.Escape)
            {
                eventArgs.Handled = true;
                _suppressTitleBlur = true;
                TitleEditor.IsVisible = false;
                TitleDisplay.IsVisible = true;
                TitleDisplay.Focus();
            }
        }

        void OnDescriptionEditorKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key != Key.Escape)
                return;

            eventArgs.Handled = true;
            _suppressDescriptionBlur = true;
            DescriptionEditor.IsVisible = false;
            CollectionDescription.IsVisible = _viewModel?.ShowDescriptionAfterEdit == true;
            CollectionDescription.Focus();
        }

        async Task SaveInlineMetadataAsync(CollectionMetadataField field)
        {
            if (_viewModel == null)
                return;

            var isTitle = field == CollectionMetadataField.Title;
            var value = isTitle ? TitleEditor.Text ?? string.Empty : DescriptionEditor.Text ?? string.Empty;

            switch (await _viewModel.SaveMetadataAsync(field, value, cancellationToken: CancellationToken.None))
            {
                case MetadataSaveOutcome.Unchanged:
                case MetadataSaveOutcome.Saved:
                    CloseInlineEditor(isTitle);
                    break;
                case MetadataSaveOutcome.Failed:
                    ReopenInlineEditor(isTitle);
                    break;
            }
        }

        void CloseInlineEditor(bool isTitle)
        {
            if (isTitle)
            {
                TitleEditor.IsVisible = false;
                TitleDisplay.IsVisible = true;
                TitleDisplay.Focus();
            }
            else
            {
                DescriptionEditor.IsVisible = false;
                CollectionDescription.IsVisible = _viewModel?.ShowDescriptionAfterEdit == true;
            }
        }

        void ReopenInlineEditor(bool isTitle)
        {
            if (isTitle)
            {
                TitleEditor.IsVisible = true;
                TitleDisplay.IsVisible = false;
                TitleEditor.Focus();
            }
            else
            {
                DescriptionEditor.IsVisible = true;
                CollectionDescription.IsVisible = false;
                DescriptionEditor.Focus();
            }
        }

        void OnDeletePlaylistClicked(object? sender, RoutedEventArgs eventArgs) =>
            _viewModel?.RequestDeletePlaylist();

        void OnDeletePlaylistConfirmed(object? sender, EventArgs eventArgs)
        {
            EventTask.RunTraced(nameof(OnDeletePlaylistConfirmed), ConfirmDeletePlaylistAsync);
        }

        async Task ConfirmDeletePlaylistAsync()
        {
            if (_viewModel == null)
                return;

            await _viewModel.ConfirmDeletePlaylistAsync();
        }
    }
}
