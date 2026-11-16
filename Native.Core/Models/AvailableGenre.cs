namespace Native.Core.Models;

public sealed record AvailableGenre(string Genre, IReadOnlyList<string> IncompatibleWith);
