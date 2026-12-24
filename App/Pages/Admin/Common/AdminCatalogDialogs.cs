using System.ComponentModel;
using Avalonia.Controls;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Pages.Admin.Common
{
    public sealed class AdminCatalogDialogs : IDisposable
    {
        readonly IAdminCatalogDialogState _catalog;

        readonly IDialogStack _dialogs;

        readonly Func<Control> _createEditor;

        Control? _editor;

        Control? _alert;

        public AdminCatalogDialogs(IAdminCatalogDialogState catalog, IDialogStack dialogs, Func<Control> createEditor)
        {
            _catalog = catalog;
            _dialogs = dialogs;
            _createEditor = createEditor;

            _catalog.PropertyChanged += OnCatalogPropertyChanged;
            _catalog.Action.PropertyChanged += OnActionPropertyChanged;
        }

        public void Dispose()
        {
            _catalog.PropertyChanged -= OnCatalogPropertyChanged;
            _catalog.Action.PropertyChanged -= OnActionPropertyChanged;
            Close(ref _alert);
            Close(ref _editor);
        }

        void OnCatalogPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(IAdminCatalogDialogState.HasEditor))
                ShowEditor();
            else if (eventArgs.PropertyName == nameof(IAdminCatalogDialogState.Deletion))
                ShowAlert();
        }

        void OnActionPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(AdminActionState.HasFailed))
                ShowAlert();
        }

        void ShowEditor()
        {
            Close(ref _editor);
            if (!_catalog.HasEditor)
                return;

            _editor = _createEditor();
            _editor.DataContext = _catalog;
            _dialogs.Show(_editor, _catalog, DialogSize.FullPageOnPhone);
        }

        void ShowAlert()
        {
            Close(ref _alert);

            if (_catalog.Action.HasFailed)
                _alert = new AdminFailureModal { DataContext = _catalog.Action };
            else if (_catalog.Deletion != null)
                _alert = new AdminDeleteConfirmation { DataContext = _catalog };

            if (_alert != null)
                _dialogs.Show(_alert, _catalog, DialogSize.Card);
        }

        void Close(ref Control? dialog)
        {
            if (dialog != null)
                _dialogs.Close(dialog);

            dialog = null;
        }
    }
}
