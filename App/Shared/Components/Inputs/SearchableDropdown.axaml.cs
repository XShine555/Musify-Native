using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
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
    public partial class SearchableDropdown : UserControl
    {
        public static readonly StyledProperty<IReadOnlyList<DropdownOption>?> OptionsProperty =
            AvaloniaProperty.Register<SearchableDropdown, IReadOnlyList<DropdownOption>?>(nameof(Options));

        public static readonly StyledProperty<string> DisplayTextProperty =
            AvaloniaProperty.Register<SearchableDropdown, string>(nameof(DisplayText), string.Empty);

        public static readonly StyledProperty<string> SearchTextProperty =
            AvaloniaProperty.Register<SearchableDropdown, string>(
                nameof(SearchText),
                string.Empty,
                defaultBindingMode: BindingMode.TwoWay);

        public static readonly StyledProperty<string?> SearchPlaceholderProperty =
            AvaloniaProperty.Register<SearchableDropdown, string?>(nameof(SearchPlaceholder));

        public static readonly StyledProperty<string?> SearchLabelProperty =
            AvaloniaProperty.Register<SearchableDropdown, string?>(nameof(SearchLabel));

        public static readonly StyledProperty<string?> LabelProperty =
            AvaloniaProperty.Register<SearchableDropdown, string?>(nameof(Label));

        public static readonly StyledProperty<bool> IsMultiSelectProperty =
            AvaloniaProperty.Register<SearchableDropdown, bool>(nameof(IsMultiSelect));

        public static readonly StyledProperty<ICommand?> ChooseCommandProperty =
            AvaloniaProperty.Register<SearchableDropdown, ICommand?>(nameof(ChooseCommand));

        public static readonly StyledProperty<double> MenuMinWidthProperty =
            AvaloniaProperty.Register<SearchableDropdown, double>(nameof(MenuMinWidth));

        readonly Flyout _menu;

        readonly PhoneSheetMode _sheetMode;

        public SearchableDropdown()
        {
            InitializeComponent();
            if (Trigger.Flyout is not Flyout menu)
                throw new InvalidOperationException("The dropdown trigger needs its menu flyout.");

            _menu = menu;
            _sheetMode = new PhoneSheetMode(Trigger, menu, Sheet);
            _menu.Opening += (_, _) => OnMenuOpening();
            _menu.Opened += (_, _) => FocusSearch();
            _menu.Closed += (_, _) => Trigger.Classes.Set("open", false);
            SearchInput.KeyDown += OnSearchKeyDown;
            Trigger.KeyDown += OnTriggerKeyDown;
            Trigger.Click += OnTriggerClicked;
            Sheet.OptionChosen += OnSheetOptionChosen;
            Sheet.SearchTextChanged += (_, _) => SearchText = Sheet.SearchText;
            Sheet.Closed += (_, _) => Trigger.Classes.Set("open", false);
            UpdateTriggerName();
        }

        public IReadOnlyList<DropdownOption>? Options
        {
            get => GetValue(OptionsProperty);
            set => SetValue(OptionsProperty, value);
        }

        public string DisplayText
        {
            get => GetValue(DisplayTextProperty);
            set => SetValue(DisplayTextProperty, value);
        }

        public string SearchText
        {
            get => GetValue(SearchTextProperty);
            set => SetValue(SearchTextProperty, value);
        }

        public string? SearchPlaceholder
        {
            get => GetValue(SearchPlaceholderProperty);
            set => SetValue(SearchPlaceholderProperty, value);
        }

        public string? SearchLabel
        {
            get => GetValue(SearchLabelProperty);
            set => SetValue(SearchLabelProperty, value);
        }

        public string? Label
        {
            get => GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        public bool IsMultiSelect
        {
            get => GetValue(IsMultiSelectProperty);
            set => SetValue(IsMultiSelectProperty, value);
        }

        public double MenuMinWidth
        {
            get => GetValue(MenuMinWidthProperty);
            set => SetValue(MenuMinWidthProperty, value);
        }

        public ICommand? ChooseCommand
        {
            get => GetValue(ChooseCommandProperty);
            set => SetValue(ChooseCommandProperty, value);
        }

        public bool IsOpen => _menu.IsOpen || Sheet.IsOpen;

        void OnTriggerClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (!_sheetMode.IsActive || Sheet.IsOpen)
                return;

            Sheet.Title = Label ?? DisplayText;
            Sheet.ShowsSearch = SearchPlaceholder != null;
            Sheet.SearchPlaceholder = SearchPlaceholder;
            Sheet.ShowsDone = IsMultiSelect;
            Sheet.SetOptions(Options);
            Sheet.SearchText = SearchText;
            Trigger.Classes.Set("open", true);
            Sheet.Open();
        }

        void OnSheetOptionChosen(object? sender, DropdownOption option)
        {
            if (ChooseCommand?.CanExecute(option) == true)
                ChooseCommand.Execute(option);

            if (!IsMultiSelect)
                Sheet.Close();
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == LabelProperty || change.Property == DisplayTextProperty)
                UpdateTriggerName();

            if (change.Property == OptionsProperty && Sheet != null && Sheet.IsOpen)
                Sheet.SetOptions(Options);
        }

        void UpdateTriggerName() =>
            AutomationProperties.SetName(
                Trigger,
                Label == null
                    ? DisplayText
                    : UiTextFormatter.Format(UiText.LabelWithValueFormat, Label, DisplayText));

        void OnMenuOpening()
        {
            MenuContent.Width = Math.Max(Trigger.Bounds.Width, MenuMinWidth);
            Trigger.Classes.Set("open", true);
        }

        void FocusSearch()
        {
            if (SearchBox.IsVisible)
                Dispatcher.UIThread.Post(() => SearchInput.Focus(NavigationMethod.Tab), DispatcherPriority.Input);
            else
                Dispatcher.UIThread.Post(() => FocusFirstOption(), DispatcherPriority.Input);
        }

        void OnTriggerKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (_menu.IsOpen || eventArgs.KeyModifiers != KeyModifiers.None
                || (eventArgs.Key != Key.Down && eventArgs.Key != Key.Up))
            {
                return;
            }

            _menu.ShowAt(Trigger);
            eventArgs.Handled = true;
        }

        void OnSearchKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key != Key.Down)
                return;

            FocusFirstOption();
            eventArgs.Handled = true;
        }

        void FocusFirstOption()
        {
            var option = OptionList.GetVisualDescendants()
                .OfType<Button>()
                .FirstOrDefault(button => button.IsEnabled);

            option?.Focus(NavigationMethod.Directional);
        }

        void OnOptionClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is not Button button || button.DataContext is not DropdownOption option || !option.IsEnabled)
                return;

            if (ChooseCommand?.CanExecute(option) == true)
                ChooseCommand.Execute(option);

            if (IsMultiSelect)
                return;

            _menu.Hide();
            Trigger.Focus(NavigationMethod.Tab);
        }
    }
}
