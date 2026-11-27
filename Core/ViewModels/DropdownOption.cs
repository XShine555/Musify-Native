namespace Musify.Native.Core.ViewModels
{
    // One row of a searchable dropdown. A null value is the choice that clears the filter; disabled rows only
    // report a state, such as an empty search.
    public sealed record DropdownOption(string? Value, string Label, bool IsEnabled, bool IsSelected);
}
