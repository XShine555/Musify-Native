namespace Musify.Native.Shell.Services
{
    // The shell content behind a dialog: blurred and not hit-testable while a dialog is open.
    public interface IDialogBackdrop
    {
        void SetDialogBackgroundState(bool isOpen);
    }
}
