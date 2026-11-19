using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components
{
    /// <summary>Matches the sidebar's 220 ms outline-to-filled icon crossfade.</summary>
    public sealed class NavigationIcon : Grid
    {
        public static readonly StyledProperty<string> KindProperty =
            AvaloniaProperty.Register<NavigationIcon, string>(nameof(Kind), "Home");

        public static readonly StyledProperty<bool> IsActiveProperty =
            AvaloniaProperty.Register<NavigationIcon, bool>(nameof(IsActive));

        readonly MusifyIcon _outline = new MusifyIcon { Size = 24 };

        readonly MusifyIcon _filled = new MusifyIcon { Size = 24, Opacity = 0 };

        public string Kind
        {
            get => GetValue(KindProperty);
            set => SetValue(KindProperty, value);
        }

        public bool IsActive
        {
            get => GetValue(IsActiveProperty);
            set => SetValue(IsActiveProperty, value);
        }

        public NavigationIcon()
        {
            Width = Height = 24;
            Children.Add(_outline);
            Children.Add(_filled);

            foreach (var icon in new[] { _outline, _filled })
            {
                icon.Bind(MusifyIcon.ForegroundProperty, this.GetResourceObservable("Musify.Brush.Icon.Secondary"));
                icon.Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = OpacityProperty,
                        Duration = TimeSpan.FromMilliseconds(220),
                        Easing = new SplineEasing(0.42, 0, 0.58, 1)
                    }
                };
            }

            UpdateIcons();
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == KindProperty || change.Property == IsActiveProperty)
                UpdateIcons();
        }

        void UpdateIcons()
        {
            _outline.Kind = Kind;
            _filled.Kind = Kind + "Active";
            _outline.Opacity = IsActive ? 0 : 1;
            _filled.Opacity = IsActive ? 1 : 0;
        }
    }
}
