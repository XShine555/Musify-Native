using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Pages.Admin.Editing;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    public abstract partial class AdminCatalogViewModel<TRow, TEditor>(
        SessionState session,
        BackgroundWork background,
        TimeProvider time,
        IErrorReporter errors,
        string operation)
        : AdminListViewModel<TRow>(session, background, time, errors, operation), IAdminCatalogDialogState
        where TRow : class
        where TEditor : class, IAdminEditor
    {
        TRow? _deletedRow;

        public AdminActionState Action { get; } = new AdminActionState(session, errors);

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasEditor))]
        public partial TEditor? Editor { get; private set; }

        [ObservableProperty]
        public partial AdminDeletionViewModel? Deletion { get; private set; }

        public bool HasEditor => Editor != null;

        public bool TryDismiss()
        {
            if (!Action.HasFailed && Deletion == null && !HasEditor)
                return false;

            if (Action.IsBusy)
                return true;

            if (Action.HasFailed)
                Action.DismissFailureCommand.Execute(null);
            else if (Deletion != null)
                CancelDelete();
            else
                CloseEditor();

            return true;
        }

        protected abstract TEditor CreateEditor(TRow row);

        protected abstract Func<CancellationToken, Task> PrepareSave(TEditor editor);

        protected abstract AdminDeletionViewModel CreateDeletion(TRow row);

        protected abstract Task DeleteAsync(
            TRow row,
            AdminDeletionRequest request,
            CancellationToken cancellationToken);

        protected virtual void OnEditorOpened(TEditor editor)
        {
        }

        protected override void OnDeactivated()
        {
            CloseEditor();
            CancelDelete();
        }

        partial void OnEditorChanged(TEditor? oldValue, TEditor? newValue)
        {
            oldValue?.Close();
            newValue?.Open();
        }

        [RelayCommand]
        void Edit(TRow? row)
        {
            if (row == null)
                return;

            var editor = CreateEditor(row);
            Editor = editor;
            OnEditorOpened(editor);
        }

        [RelayCommand]
        void CloseEditor() => Editor = null;

        [RelayCommand]
        Task SaveAsync(CancellationToken cancellationToken)
        {
            var editor = Editor;
            if (editor == null || !editor.CanSave)
                return Task.CompletedTask;

            var save = PrepareSave(editor);

            return Action.RunAsync(
                async token =>
                {
                    await save(token);
                    if (ReferenceEquals(Editor, editor))
                        CloseEditor();
                },
                cancellationToken);
        }

        [RelayCommand]
        void RequestDelete(TRow? row)
        {
            if (row == null)
                return;

            _deletedRow = row;
            Deletion = CreateDeletion(row);
        }

        [RelayCommand]
        void CancelDelete()
        {
            _deletedRow = null;
            Deletion = null;
        }

        [RelayCommand]
        Task ConfirmDeleteAsync(CancellationToken cancellationToken)
        {
            var row = _deletedRow;
            var deletion = Deletion;
            if (row == null || deletion == null || !deletion.HasReason)
                return Task.CompletedTask;

            var request = new AdminDeletionRequest(deletion.Reason.Trim());

            return Action.RunAsync(
                async token =>
                {
                    await DeleteAsync(row, request, token);
                    RemoveItem(row);
                    if (ReferenceEquals(Deletion, deletion))
                        CancelDelete();
                },
                cancellationToken);
        }
    }
}
