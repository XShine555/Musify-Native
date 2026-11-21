namespace Musify.Native.Core.PlayBack
{
    sealed record PendingToggle(
        string Command,
        long RequestedAt,
        long EngineCalledAt,
        bool ExpectedIsPlaying,
        ButtonInput? Input);
}
