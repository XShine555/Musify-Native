namespace Musify.Native.Core.Pages.Shell
{
    // The account change this app is causing itself, which its own flow already finishes.
    public enum SessionTransition
    {
        Unknown = 0,
        None,
        Restoring,
        SigningIn
    }
}
