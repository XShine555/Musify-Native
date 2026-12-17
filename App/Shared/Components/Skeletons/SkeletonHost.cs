using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Musify.Native.Core.Localization;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components.Skeletons
{
    // The skeleton of one loading view: shows its shapes while active, animates them and tells screen readers.
    public sealed class SkeletonHost : Decorator
    {
        const string AnimatedClass = "animated";

        public static readonly StyledProperty<bool> IsActiveProperty =
            AvaloniaProperty.Register<SkeletonHost, bool>(nameof(IsActive));

        bool _isAttached;

        public SkeletonHost()
        {
            IsVisible = false;
            IsHitTestVisible = false;
            AutomationProperties.SetName(this, UiText.Loading);
            AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);
        }

        public bool IsActive
        {
            get => GetValue(IsActiveProperty);
            set => SetValue(IsActiveProperty, value);
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs eventArgs)
        {
            base.OnAttachedToVisualTree(eventArgs);
            _isAttached = true;
            Update();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs eventArgs)
        {
            base.OnDetachedFromVisualTree(eventArgs);
            _isAttached = false;
            Update();
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == IsActiveProperty)
                Update();
        }

        void Update()
        {
            var isShown = _isAttached && IsActive;
            IsVisible = IsActive;
            Classes.Set(AnimatedClass, isShown && MotionSettings.IsEnabled);
        }
    }
}
