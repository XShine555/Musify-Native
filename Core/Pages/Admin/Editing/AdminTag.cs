namespace Musify.Native.Core.Pages.Admin.Editing
{
    // A pill of an administration tag field. A removable tag is a co-author the administrator can take off.
    public sealed record AdminTag(string Key, string Label, bool IsRemovable);
}
