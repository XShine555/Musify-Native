namespace Native.Core.State.Library
{
    internal sealed record LibraryLoadSection<T>(T? Value, Exception? Error);
}
