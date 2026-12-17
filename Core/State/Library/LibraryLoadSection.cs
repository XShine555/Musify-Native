namespace Musify.Native.Core.State.Library
{
    sealed record LibraryLoadSection<T>(T? Value, Exception? Error)
    {
        public T RequireValue() =>
            Value ?? throw new InvalidOperationException("The library section loaded without a value.");
    }
}
