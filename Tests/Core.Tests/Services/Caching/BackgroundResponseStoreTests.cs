using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Caching;

namespace Musify.Native.Core.Tests.Services.Caching
{
    public sealed class BackgroundResponseStoreTests : IAsyncLifetime
    {
        static readonly CacheKey _key = new CacheKey("account", "playlists/1");

        readonly string _directory = Path.Combine(Path.GetTempPath(), $"musify-queue-{Guid.NewGuid():N}");

        readonly BackgroundWork _background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);

        readonly FileResponseStore _files;

        readonly BackgroundResponseStore _store;

        public BackgroundResponseStoreTests()
        {
            _files = new FileResponseStore(
                _directory, 1024 * 1024, TimeProvider.System, NullLogger<FileResponseStore>.Instance);
            _store = new BackgroundResponseStore(_files, _background);
        }

        public ValueTask InitializeAsync() => ValueTask.CompletedTask;

        public async ValueTask DisposeAsync()
        {
            await _background.DisposeAsync();
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }

        [Fact]
        public async Task AResponseIsReadableBeforeItReachesTheDisk()
        {
            _store.Write(_key, [1, 2]);

            Assert.Equal(new byte[] { 1, 2 }, await _store.ReadAsync(_key, TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task TheLatestOfSeveralWritesIsKept()
        {
            for (byte version = 0; version < 20; version++)
                _store.Write(_key, [version]);

            Assert.Equal(new byte[] { 19 }, await _store.ReadAsync(_key, TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task DeletingAScopeAlsoDiscardsItsPendingWrites()
        {
            for (var index = 0; index < 50; index++)
                _store.Write(new CacheKey("account", $"playlists/{index}"), [1]);

            _store.DeleteScope("account");
            await _background.DisposeAsync();

            for (var index = 0; index < 50; index++)
                Assert.Null(await _files.ReadAsync(
                    new CacheKey("account", $"playlists/{index}"),
                    TestContext.Current.CancellationToken));
        }
    }
}
