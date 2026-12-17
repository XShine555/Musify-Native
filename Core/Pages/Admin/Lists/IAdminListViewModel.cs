namespace Musify.Native.Core.Pages.Admin.Lists
{
    // The lifetime of an administration list page: it loads while shown and asks for more rows near its end.
    public interface IAdminListViewModel
    {
        void Activate();

        void Deactivate();

        void RequestNextPage();
    }
}
