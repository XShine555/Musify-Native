namespace Musify.Native.Core.Session
{
    public sealed record RequestResult(bool IsLatest, Exception? Error);
}
