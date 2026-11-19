namespace Musify.Native.Core.State.Library
{
    sealed record LibraryLoadSection<T>(T? Value, Exception? Error);
}
