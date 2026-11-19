using Musify.Native.Core.State.Library;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Library
{
    sealed record AlbumCreateCase(TestUploadServer Upload, HttpClient Http, SessionState Session,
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
