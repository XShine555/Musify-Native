namespace Musify.Native.Core.Models.Tracks
{
    public sealed record AvailableGenre(string Genre, IReadOnlyList<string> IncompatibleWith);
}
