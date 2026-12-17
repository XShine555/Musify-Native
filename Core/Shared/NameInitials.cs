namespace Musify.Native.Core.Shared
{
    public static class NameInitials
    {
        const int MaximumLetters = 2;

        public static string FromName(string name) => string.Concat(
            name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(MaximumLetters)
                .Select(word => char.ToUpperInvariant(word[0])));
    }
}
