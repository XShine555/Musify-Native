using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Services.Caching;

namespace Musify.Native.Core.Tests.Services.Caching
{
    public sealed class FileResponseStoreTests : IDisposable
    {
        const int MaximumBytes = 1000;

        readonly string _directory = Path.Combine(Path.GetTempPath(), $"musify-store-{Guid.NewGuid():N}");

        [Fact]
        public async Task AWrittenBodyIsReadBack()
        {
            var store = CreateStore();

            await store.WriteAsync("scope", "key", [1, 2, 3], TestContext.Current.CancellationToken);

            Assert.Equal(
                new byte[] { 1, 2, 3 },
                await store.ReadAsync("scope", "key", TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ScopesDoNotShareEntries()
        {
            var store = CreateStore();

            await store.WriteAsync("a", "key", [1], TestContext.Current.CancellationToken);

            Assert.Null(await store.ReadAsync("b", "key", TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task DeletingAScopeRemovesItsEntriesOnly()
        {
            var store = CreateStore();
            await store.WriteAsync("a", "key", [1], TestContext.Current.CancellationToken);
            await store.WriteAsync("b", "key", [2], TestContext.Current.CancellationToken);

            store.DeleteScope("a");

            Assert.Null(await store.ReadAsync("a", "key", TestContext.Current.CancellationToken));
            Assert.NotNull(await store.ReadAsync("b", "key", TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ABodyLargerThanTheLimitIsNotStored()
        {
            var store = CreateStore();

            await store.WriteAsync("a", "big", new byte[MaximumBytes + 1], TestContext.Current.CancellationToken);

            Assert.Null(await store.ReadAsync("a", "big", TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task TheOldestEntriesAreTrimmedWhenTheLimitIsExceeded()
        {
            var store = CreateStore();
            const int bodyBytes = 100;
            for (var index = 0; index < 64; index++)
                await store.WriteAsync("a", $"key-{index}", new byte[bodyBytes], TestContext.Current.CancellationToken);

            var remainingBytes = new DirectoryInfo(_directory)
                .EnumerateFiles("*.bin", SearchOption.AllDirectories)
                .Sum(file => file.Length);

            Assert.True(remainingBytes <= MaximumBytes);
            Assert.NotNull(await store.ReadAsync("a", "key-63", TestContext.Current.CancellationToken));
        }

        public void Dispose()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }

        FileResponseStore CreateStore() =>
            new FileResponseStore(_directory, MaximumBytes, TimeProvider.System, NullLogger<FileResponseStore>.Instance);
    }
}
