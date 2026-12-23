namespace Musify.Native.Core.Pages.Admin.Editing
{
    public interface IAdminEditor
    {
        bool CanSave { get; }

        void Open();

        void Close();
    }
}
