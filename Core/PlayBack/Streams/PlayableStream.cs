namespace Musify.Native.Core.PlayBack.Streams
{
    public sealed record PlayableStream(Uri Address, double PreviewDurationSeconds, Guid? ListenId);
}
