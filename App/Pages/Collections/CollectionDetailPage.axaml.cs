using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Musify.Native.Core.Pages.Collections;
using Musify.Native.Core.Services.Background;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Collections
{
    public partial class CollectionDetailPage : View<CollectionDetailViewModel>
    {
        readonly BackgroundWork _background;

        CollectionDetailViewModel? _observedViewModel;

        bool _suppressTitleBlur;

        bool _suppressDescriptionBlur;

        public CollectionDetailPage(BackgroundWork background)
        {
            _background = background;
            InitializeComponent();
            DataContextChanged += (_, _) => BindViewModel();

            AttachedToVisualTree += (_, _) => BindViewModel();

            DetachedFromVisualTree += (_, _) => UnbindViewModel();
        }

        bool CanEditMetadata => ViewModel?.CanEditMetadata == true;

        void BindViewModel()
        {
            UnbindViewModel();
            _observedViewModel = ViewModel;

            if (_observedViewModel == null)
                return;

            _observedViewModel.PropertyChanged += OnViewModelPropertyChanged;
            _observedViewModel.Activate();
        }

        void UnbindViewModel()
        {
            if (_observedViewModel == null)
                return;

            _observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _observedViewModel.Deactivate();
            _observedViewModel = null;
        }

        void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName != nameof(CollectionDetailViewModel.ShowDescription))
                return;

            CollectionDescription.IsVisible = ViewModel?.ShowDescription == true && !TitleEditor.IsVisible;
        }

        void OnAddSongsRequested(object? sender, RoutedEventArgs eventArgs)
        {
            if (ViewModel?.Library.CanManageSelectedCollection != true)
                return;

            AddSongsPanel.IsVisible = true;
            AddSongsPanel.IsExpanded = true;
            AddSongsPanel.BringIntoView();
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
            var draft = ViewModel?.BeginMetadataEdit(CollectionMetadataField.Title);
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
            var draft = ViewModel?.BeginMetadataEdit(CollectionMetadataField.Description);
            if (draft == null)
                return;

            DescriptionEditor.Text = draft;
            CollectionDescription.IsVisible = false;
            DescriptionEditor.IsVisible = true;
            DescriptionEditor.Focus();
        }

        void OnTitleLostFocus(object? sender, RoutedEventArgs eventArgs)
        {
            _background.Run(_ => SaveTitleOnLostFocusAsync(), nameof(OnTitleLostFocus));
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
            _background.Run(_ => SaveDescriptionOnLostFocusAsync(), nameof(OnDescriptionLostFocus));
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
            _background.Run(_ => HandleTitleEditorKeyAsync(eventArgs), nameof(OnTitleEditorKeyDown));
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
            CollectionDescription.IsVisible = ViewModel?.ShowDescriptionAfterEdit == true;
            CollectionDescription.Focus();
        }

        async Task SaveInlineMetadataAsync(CollectionMetadataField field)
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            var isTitle = field == CollectionMetadataField.Title;
            var value = isTitle ? TitleEditor.Text ?? string.Empty : DescriptionEditor.Text ?? string.Empty;

            // A committed inline edit is the user's decision and must not be lost when the page navigates away mid-save.
            switch (await viewModel.SaveMetadataAsync(field, value, cancellationToken: CancellationToken.None))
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
                CollectionDescription.IsVisible = ViewModel?.ShowDescriptionAfterEdit == true;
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

    }
}
