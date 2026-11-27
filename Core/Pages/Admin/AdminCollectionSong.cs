namespace Musify.Native.Core.Pages.Admin
{
    public sealed record AdminCollectionSong(Guid Id, string Title, string Artist, double DurationSeconds)
    {
        public string DurationText => AdminFormat.Duration(DurationSeconds);

        public string OptionLabel => $"{Title}, {Artist}";

        public string RemoveLabel { get; init; } = string.Empty;
    }
}
