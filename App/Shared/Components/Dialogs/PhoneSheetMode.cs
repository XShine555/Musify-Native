using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components.Dialogs
{
    public sealed class PhoneSheetMode
    {
        readonly Button _trigger;

        readonly FlyoutBase _menu;

        readonly OptionSheet _sheet;

        TopLevel? _topLevel;

        public PhoneSheetMode(Button trigger, FlyoutBase menu, OptionSheet sheet)
        {
            _trigger = trigger;
            _menu = menu;
            _sheet = sheet;
            trigger.AttachedToVisualTree += (_, _) => Follow(TopLevel.GetTopLevel(trigger));
            trigger.DetachedFromVisualTree += (_, _) => Follow(null);
        }

        public bool IsActive { get; private set; }

        void Follow(TopLevel? topLevel)
        {
            if (_topLevel != null)
                _topLevel.SizeChanged -= OnSizeChanged;

            _topLevel = topLevel;
            if (topLevel == null)
            {
                _sheet.Close();
                return;
            }

            topLevel.SizeChanged += OnSizeChanged;
            Update();
        }

        void OnSizeChanged(object? sender, SizeChangedEventArgs eventArgs) => Update();

        void Update()
        {
            var isPhone = ViewportClasses.IsPhone(_trigger);
            if (isPhone == IsActive)
                return;

            IsActive = isPhone;
            if (isPhone)
            {
                _menu.Hide();
                _trigger.Flyout = null;
            }
            else
            {
                _sheet.Close();
                _trigger.Flyout = _menu;
            }
        }
    }
}
