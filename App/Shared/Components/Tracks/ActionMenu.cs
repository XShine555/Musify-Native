using System.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Shared.Components.Tracks
{
    public sealed class ActionMenu(Control host)
    {
        readonly ActionMenuItemFactory _items = new ActionMenuItemFactory(host);

        ContextMenu? _menu;

        Control? _anchor;

        TopLevel? _owner;

        TopLevel? _popup;

        public bool IsOpen => _menu?.IsOpen == true;

        public void Show(Control anchor, string title, IReadOnlyList<MenuAction> actions)
        {
            Close();
            if (actions.Count == 0)
                return;

            if (ViewportClasses.IsPhone(anchor))
                OptionSheet.ShowActionList(anchor, title, actions);
            else
                Open(anchor, actions);
        }

        public void Close() => _menu?.Close();

        void Open(Control anchor, IReadOnlyList<MenuAction> actions)
        {
            var menu = new ContextMenu { Classes = { "musify-album-context" }, Placement = PlacementMode.Pointer };
            foreach (var action in actions)
                menu.Items.Add(_items.Create(action));

            MenuExitMotion.Attach(menu);
            foreach (var item in AllItems(menu.Items))
                item.PropertyChanged += OnItemPropertyChanged;

            _menu = menu;
            _anchor = anchor;
            _owner = TopLevel.GetTopLevel(anchor);
            anchor.ContextMenu = menu;
            menu.Closed += OnClosed;
            menu.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
            _owner?.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);

            menu.Open(anchor);
            _popup = TopLevel.GetTopLevel(menu);
            _popup?.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);

            Dispatcher.UIThread.Post(() => FocusFirstItem(menu), DispatcherPriority.Input);
        }

        static void FocusFirstItem(ContextMenu menu)
        {
            if (menu.IsOpen)
                menu.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsEnabled)?.Focus();
        }

        void OnKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (_menu == null || !_menu.IsOpen || eventArgs.Handled || eventArgs.Key != Key.Escape)
                return;

            var openSubmenu = AllItems(_menu.Items).FirstOrDefault(item => item.IsSubMenuOpen);
            if (openSubmenu != null)
            {
                openSubmenu.IsSubMenuOpen = false;
                openSubmenu.Focus();
            }
            else
            {
                var anchor = _anchor;
                _menu.Close();
                anchor?.Focus();
            }

            eventArgs.Handled = true;
        }

        void OnClosed(object? sender, EventArgs eventArgs)
        {
            if (sender is not ContextMenu menu)
                return;

            foreach (var item in AllItems(menu.Items))
                item.PropertyChanged -= OnItemPropertyChanged;

            menu.Closed -= OnClosed;
            menu.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
            if (!ReferenceEquals(_menu, menu))
                return;

            _owner?.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
            _popup?.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
            if (_anchor?.ContextMenu == menu)
                _anchor.ContextMenu = null;

            _menu = null;
            _anchor = null;
            _owner = null;
            _popup = null;
        }

        void OnItemPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs eventArgs)
        {
            if (sender is MenuItem item && eventArgs.Property == MenuItem.IsSubMenuOpenProperty && item.IsSubMenuOpen)
                Dispatcher.UIThread.Post(() => StyleSubmenu(item), DispatcherPriority.Input);
        }

        static void StyleSubmenu(MenuItem item)
        {
            if (!item.IsSubMenuOpen)
                return;

            var popup = item.GetVisualDescendants().OfType<Popup>().FirstOrDefault(candidate => candidate.IsOpen);
            if (popup?.Child is Border surface)
                surface.Classes.Add("musify-album-playlist-submenu-surface");
        }

        static IEnumerable<MenuItem> AllItems(IEnumerable items)
        {
            foreach (var item in items.OfType<MenuItem>())
            {
                yield return item;
                foreach (var nested in AllItems(item.Items))
                    yield return nested;
            }
        }
    }
}
