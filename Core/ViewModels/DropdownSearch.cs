namespace Musify.Native.Core.ViewModels
{
    // Mirrors the WebApp searchOptions helper: options are matched on their visible label.
    public static class DropdownSearch
    {
        public static IReadOnlyList<DropdownOption> Filter(
            IReadOnlyList<DropdownOption> options,
            string searchText,
            string emptyMessage)
        {
            var text = searchText.Trim();
            var matches = options
                .Where(option => option.Label.Contains(text, StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (matches.Length == 0)
                return [new DropdownOption(Value: null, emptyMessage, IsEnabled: false, IsSelected: false)];

            return matches;
        }
    }
}
