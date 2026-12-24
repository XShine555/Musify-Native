using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Services.Caching;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Services.Caching
{
    public sealed class FileResponseStoreTests : IDisposable
    {
        const int MaximumBytes = 1000;

        readonly string _directory = Path.Combine(Path.GetTempPath(), $"musify-store-{Guid.NewGuid():N}");

        readonly FakeTimeProvider _time = TestClock.Create();

        [Fact]
        public async Task AWrittenBodyIsReadBack()
        {
            var store = CreateStore();

            await store.WriteAsync(new CacheKey("scope", "key"), [1, 2, 3], TestContext.Current.CancellationToken);

            Assert.Equal(
                new byte[] { 1, 2, 3 },
                await store.ReadAsync(new CacheKey("scope", "key"), TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ScopesDoNotShareEntries()
        {
            var store = CreateStore();

            await store.WriteAsync(new CacheKey("a", "key"), [1], TestContext.Current.CancellationToken);

            Assert.Null(await store.ReadAsync(new CacheKey("b", "key"), TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task DeletingAScopeRemovesItsEntriesOnly()
        {
            var store = CreateStore();
            await store.WriteAsync(new CacheKey("a", "key"), [1], TestContext.Current.CancellationToken);
            await store.WriteAsync(new CacheKey("b", "key"), [2], TestContext.Current.CancellationToken);

            store.DeleteScope("a");

            Assert.Null(await store.ReadAsync(new CacheKey("a", "key"), TestContext.Current.CancellationToken));
            Assert.NotNull(await store.ReadAsync(new CacheKey("b", "key"), TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ABodyLargerThanTheLimitIsNotStored()
        {
            var store = CreateStore();

            await store.WriteAsync(new CacheKey("a", "big"), new byte[MaximumBytes + 1], TestContext.Current.CancellationToken);

            Assert.Null(await store.ReadAsync(new CacheKey("a", "big"), TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task TheOldestEntriesAreTrimmedWhenTheLimitIsExceeded()
        {
            var store = CreateStore();
            const int bodyBytes = 100;
            for (var index = 0; index < 64; index++)
            {
                _time.Advance(TimeSpan.FromSeconds(1));
                await store.WriteAsync(new CacheKey("a", $"key-{index}"), new byte[bodyBytes], TestContext.Current.CancellationToken);
            }

            var remainingBytes = new DirectoryInfo(_directory)
                .EnumerateFiles("*.bin", SearchOption.AllDirectories)
                .Sum(file => file.Length);

            Assert.True(remainingBytes <= MaximumBytes);
            Assert.NotNull(await store.ReadAsync(new CacheKey("a", "key-63"), TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ACancelledWriteLeavesNoTemporaryFile()
        {
            var store = CreateStore();
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => store.WriteAsync(new CacheKey("a", "key"), [1], cancellation.Token));

            Assert.Empty(Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories));
        }

        public void Dispose()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }

        FileResponseStore CreateStore() =>
            new FileResponseStore(_directory, MaximumBytes, _time, NullLogger<FileResponseStore>.Instance);
    }
}
