namespace Musify.Native.Core.State.Library
{
    sealed record LibraryLoadSection<T>(T? Value, Exception? Error)
    {
        // Callers check Error first; a section without an error always carries its value.
        public T RequireValue() =>
            Value ?? throw new InvalidOperationException("The library section loaded without a value.");
    }
}
