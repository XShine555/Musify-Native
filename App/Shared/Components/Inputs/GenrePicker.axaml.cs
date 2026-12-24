using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Shared.Components.Inputs
{
    public sealed partial class GenrePicker : View<GenreSelectionViewModel>
    {
        public static readonly FuncValueConverter<string, string> DisplayNameConverter =
            new FuncValueConverter<string, string>(genre => GenreNames.DisplayName(genre ?? string.Empty));

        public static readonly FuncValueConverter<IEnumerable<string>, string> DisplayNameListConverter =
            new FuncValueConverter<IEnumerable<string>, string>(genres =>
                string.Join(", ", (genres ?? []).Select(GenreNames.DisplayName)));

        public static readonly FuncValueConverter<string, string> RemoveLabelConverter =
            new FuncValueConverter<string, string>(genre =>
                UiTextFormatter.Format(UiText.RemoveTagFormat, GenreNames.DisplayName(genre ?? string.Empty)));

        readonly List<Control> _optionItems = [];

        readonly MenuFlyout _menu;

        readonly PhoneSheetMode _sheetMode;

        GenreSelectionViewModel? _observed;

        public GenrePicker()
        {
            InitializeComponent();
            if (AddButton.Flyout is not MenuFlyout menu)
                throw new InvalidOperationException("The genre button needs its menu flyout.");

            _menu = menu;
            _sheetMode = new PhoneSheetMode(AddButton, menu, Sheet);
            MenuExitMotion.Attach(menu);
            AddButton.Click += OnAddClicked;
            Sheet.OptionChosen += OnSheetOptionChosen;
            Sheet.SearchTextChanged += (_, _) => ShowSheetOptions();
        }

        protected override void OnDataContextChanged(EventArgs eventArgs)
        {
            base.OnDataContextChanged(eventArgs);

            SearchItem.DataContext = ViewModel;
            NoMatchItem.DataContext = ViewModel;
            if (this.IsAttachedToVisualTree())
                Observe(ViewModel);
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs eventArgs)
        {
            base.OnAttachedToVisualTree(eventArgs);
            Observe(ViewModel);
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs eventArgs)
        {
            base.OnDetachedFromVisualTree(eventArgs);
            Observe(null);
        }

        void Observe(GenreSelectionViewModel? selection)
        {
            if (_observed != null)
                _observed.PropertyChanged -= OnSelectionPropertyChanged;

            _observed = selection;
            if (_observed == null)
                return;

            _observed.PropertyChanged += OnSelectionPropertyChanged;
            ShowOptions();
            ShowSelection();
        }

        void OnSelectionPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(GenreSelectionViewModel.Options))
                ShowOptions();
            else if (eventArgs.PropertyName == nameof(GenreSelectionViewModel.Selected))
                ShowSelection();
        }

        void OnAddClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (!_sheetMode.IsActive || Sheet.IsOpen)
                return;

            Sheet.Title = UiText.AddGenres;
            Sheet.ShowsSearch = true;
            Sheet.SearchPlaceholder = UiText.SearchGenres;
            Sheet.ShowsDone = false;
            Sheet.SearchText = string.Empty;
            ShowSheetOptions();
            Sheet.Open();
        }

        void ShowSheetOptions()
        {
            if (ViewModel == null)
                return;

            ViewModel.SearchText = Sheet.SearchText;
            Sheet.SetOptions(ViewModel.Options
                .Where(option => option.IsMatch)
                .Select(option => new DropdownOption(
                    option.Genre,
                    option.DisplayName,
                    option.IsAvailable,
                    IsSelected: false)));
        }

        void OnSheetOptionChosen(object? sender, DropdownOption option)
        {
            ViewModel?.AddCommand.Execute(option.Value);
            Sheet.Close();
        }

        void ShowOptions()
        {
            foreach (var item in _optionItems)
                _menu.Items.Remove(item);

            _optionItems.Clear();
            var index = _menu.Items.IndexOf(NoMatchItem);
            foreach (var option in ViewModel?.Options ?? [])
            {
                var item = BuildItem("OptionTemplate", option);
                _optionItems.Add(item);
                _menu.Items.Insert(index++, item);
            }
        }

        void ShowSelection()
        {
            while (Pills.Children.Count > 1)
                Pills.Children.RemoveAt(0);

            var selected = ViewModel?.Selected ?? [];
            for (var index = 0; index < selected.Count; index++)
                Pills.Children.Insert(index, BuildItem("PillTemplate", selected[index]));
        }

        Control BuildItem(string templateKey, object item)
        {
            if (Resources[templateKey] is not IDataTemplate template || template.Build(item) is not Control control)
                throw new InvalidOperationException($"The genre picker needs its {templateKey} template.");

            control.DataContext = item;

            return control;
        }

        void OnOptionClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Control item && item.DataContext is GenreOptionViewModel option)
                ViewModel?.AddCommand.Execute(option.Genre);
        }

        void OnRemoveClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Control pill && pill.DataContext is string genre)
                ViewModel?.RemoveCommand.Execute(genre);
        }

        void OnMenuOpened(object? sender, EventArgs eventArgs) =>
            Dispatcher.UIThread.Post(() => SearchInput.Focus(NavigationMethod.Tab), DispatcherPriority.Input);

        void OnMenuClosed(object? sender, EventArgs eventArgs)
        {
            if (ViewModel != null)
                ViewModel.SearchText = string.Empty;
        }
    }
}
