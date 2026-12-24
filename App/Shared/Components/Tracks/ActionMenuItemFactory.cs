using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Components.Icons;

namespace Musify.Native.Shared.Components.Tracks
{
    public sealed class ActionMenuItemFactory(Control host)
    {
        const string PrimaryTextBrush = "Musify.Brush.Text.Primary";

        const string SecondaryTextBrush = "Musify.Brush.Text.Secondary";

        const double IconSize = 18;

        public MenuItem Create(MenuAction action)
        {
            var item = CreateItem(action, "musify-album-context-item", SecondaryTextBrush);
            item.Classes.Set("unavailable", !action.IsEnabled && !action.IsSubmenu);
            if (action.HasIcon)
                item.Icon = CreateIcon(action.Icon);

            foreach (var child in action.Children)
                item.Items.Add(CreateItem(child, "musify-album-playlist-item", PrimaryTextBrush));

            return item;
        }

        MenuItem CreateItem(MenuAction action, string itemClass, string foregroundResource)
        {
            var item = new MenuItem
            {
                Header = CreateHeader(action.Label, foregroundResource),
                IsEnabled = action.IsEnabled,
                Classes = { itemClass }
            };
            AutomationProperties.SetName(item, action.Label);
            if (!action.IsSubmenu)
                item.Click += (_, _) => action.Invoke();

            return item;
        }

        MusifyIcon CreateIcon(IconKind kind)
        {
            var icon = new MusifyIcon { Kind = kind, Size = IconSize };
            icon.Bind(TemplatedControl.ForegroundProperty, host.GetResourceObservable("Musify.Brush.Icon.Secondary"));

            return icon;
        }

        TextBlock CreateHeader(string text, string foregroundResource)
        {
            var header = new TextBlock
            {
                Text = text,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            header.Bind(TextBlock.ForegroundProperty, host.GetResourceObservable(foregroundResource));
            AutomationProperties.SetName(header, text);

            return header;
        }
    }
}
