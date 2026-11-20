namespace Musify.Native.Core.Pages.Home
{
    public sealed record HomeLoadResult<T>(T? Value, Exception? Error);
}
