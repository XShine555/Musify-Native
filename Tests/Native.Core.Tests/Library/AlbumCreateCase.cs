using Native.Core.State.Library;
using Native.Core.State.Session;
using Native.Core.Tests.Support;
using Native.Core.ViewModels;

namespace Native.Core.Tests.Library
{
    internal sealed record AlbumCreateCase(TestUploadServer Upload, HttpClient Http, SessionState Session,
        LibraryStore Store, AlbumLibraryService Service, SessionLease Lease, MemoryStream Content,
        AlbumCreateResult? Result, bool IsKnownFailure,
        Func<(int Reserve, int Create, int AddTrack)> GetCounts) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Content.Dispose();
            Lease.Dispose();
            Store.Dispose();
            Session.Dispose();
            Http.Dispose();
            await Upload.DisposeAsync();
        }
    }
}
