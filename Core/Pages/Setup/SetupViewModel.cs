namespace Musify.Native.Core.Pages.Setup
{
    public sealed class SetupViewModel(string reason)
    {
        public string Reason { get; } = reason;
    }
}
