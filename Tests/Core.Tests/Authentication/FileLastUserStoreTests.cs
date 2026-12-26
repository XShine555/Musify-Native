using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Authentication;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Tests.Authentication
{
    public sealed class FileLastUserStoreTests : IDisposable
    {
        static readonly AuthenticatedUser _user = new AuthenticatedUser("user-1", "Test User");

        readonly string _directory = Path.Combine(Path.GetTempPath(), $"musify-last-user-{Guid.NewGuid():N}");

        readonly FileLastUserStore _store;

        public FileLastUserStoreTests()
        {
            _store = new FileLastUserStore(UserPath, NullLogger<FileLastUserStore>.Instance);
        }

        string UserPath => Path.Combine(_directory, "last-user.json");

        public void Dispose()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }

        [Fact]
        public async Task TheSavedUserIsRead()
        {
            await _store.SaveAsync(_user, TestContext.Current.CancellationToken);

            Assert.Equal(_user, await _store.LoadAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ThereIsNoUserBeforeTheFirstSave() =>
            Assert.Null(await _store.LoadAsync(TestContext.Current.CancellationToken));

        [Theory]
        [InlineData("")]
        [InlineData("{\"id\":\"user-1\"")]
        [InlineData("not json")]
        public async Task ADamagedFileIsNoUser(string content)
        {
            Directory.CreateDirectory(_directory);
            await File.WriteAllTextAsync(UserPath, content, TestContext.Current.CancellationToken);

            Assert.Null(await _store.LoadAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ClearingDeletesTheFile()
        {
            await _store.SaveAsync(_user, TestContext.Current.CancellationToken);

            await _store.ClearAsync(TestContext.Current.CancellationToken);

            Assert.False(File.Exists(UserPath));
            Assert.Null(await _store.LoadAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ClearingWithoutAFileIsHarmless()
        {
            await _store.ClearAsync(TestContext.Current.CancellationToken);

            Assert.False(File.Exists(UserPath));
        }
    }
}
