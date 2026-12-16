namespace Musify.Native.Core.Shared
{
    public static class NameInitials
    {
        const int MaximumLetters = 2;

        // The upper-case first letters of the first two words of a name, as shown on an avatar.
        public static string FromName(string name) => string.Concat(
            name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(MaximumLetters)
                .Select(word => char.ToUpperInvariant(word[0])));
    }
}
