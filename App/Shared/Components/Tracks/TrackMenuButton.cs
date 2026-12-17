using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Musify.Native.Shared.Components.Icons;

namespace Musify.Native.Shared.Components.Tracks
{
    // The three-dot button of a song row. Pressing it asks the page to open the same menu a right click opens.
    public sealed class TrackMenuButton : Button
    {
        public static readonly RoutedEvent<RoutedEventArgs> MenuRequestedEvent =
            RoutedEvent.Register<TrackMenuButton, RoutedEventArgs>(nameof(MenuRequested), RoutingStrategies.Bubble);

        public TrackMenuButton()
        {
            Classes.Add("icon-button");
            Classes.Add("track-menu-button");
            Content = new MusifyIcon { Kind = "MoreVert", Size = 24 };
            AutomationProperties.SetName(this, Core.Localization.UiText.MoreActions);
        }

        protected override Type StyleKeyOverride => typeof(Button);

        public event EventHandler<RoutedEventArgs>? MenuRequested
        {
            add => AddHandler(MenuRequestedEvent, value);
            remove => RemoveHandler(MenuRequestedEvent, value);
        }

        protected override void OnClick()
        {
            base.OnClick();
            RaiseEvent(new RoutedEventArgs(MenuRequestedEvent, this));
        }
    }
}
