namespace Native.Models
{
    public sealed record AvailableGenre(string Genre, IReadOnlyList<string> IncompatibleWith);
}
