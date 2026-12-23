using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Musify.Native.Shared.Components.Icons;

namespace Musify.Native.Shared.Components.Tracks
{
    public sealed class MusicMenuItemFactory(Control host)
    {
        const string PrimaryTextBrush = "Musify.Brush.Text.Primary";

        const string SecondaryTextBrush = "Musify.Brush.Text.Secondary";

        const double IconSize = 18;

        public MenuItem CreateAction(string label, string icon, bool isEnabled, Action invoke)
        {
            var item = CreateUnavailableOrEnabled(label, icon, isEnabled);
            item.Click += (_, _) => invoke();

            return item;
        }

        public MenuItem CreateUnavailable(string label, string icon) =>
            CreateUnavailableOrEnabled(label, icon, isEnabled: false);

        public MenuItem CreateSubmenu(string label, IReadOnlyList<MenuItem> children)
        {
            var parent = new MenuItem
            {
                Header = CreateHeader(label, SecondaryTextBrush),
                IsEnabled = children.Count > 0,
                Classes = { "musify-album-context-item" }
            };
            foreach (var child in children)
                parent.Items.Add(child);

            return parent;
        }

        public MenuItem CreatePlaylist(string name, Action invoke)
        {
            var item = new MenuItem
            {
                Header = CreateHeader(name, PrimaryTextBrush),
                Classes = { "musify-album-playlist-item" }
            };
            AutomationProperties.SetName(item, name);
            item.Click += (_, _) => invoke();

            return item;
        }

        public MusifyIcon CreateIcon(string kind)
        {
            var icon = new MusifyIcon { Kind = kind, Size = IconSize };
            icon.Bind(TemplatedControl.ForegroundProperty, host.GetResourceObservable("Musify.Brush.Icon.Secondary"));

            return icon;
        }

        MenuItem CreateUnavailableOrEnabled(string label, string icon, bool isEnabled)
        {
            var item = new MenuItem
            {
                Header = CreateHeader(label, SecondaryTextBrush),
                Icon = CreateIcon(icon),
                IsEnabled = isEnabled,
                Classes = { "musify-album-context-item" }
            };
            item.Classes.Set("unavailable", !isEnabled);

            return item;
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
