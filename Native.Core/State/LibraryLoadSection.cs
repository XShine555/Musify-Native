namespace Native.Core.State;

internal sealed record LibraryLoadSection<T>(T? Value, Exception? Error);
