using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Editors;
using Xunit;

namespace Musify.Native.Core.Tests.Pages.Editors
{
    public sealed class UploadDraftViewModelTests
    {
        [Fact]
        public void GenresAreListedByTheirDisplayName()
        {
            var draft = CreateDraft();

            draft.Tags = ["Pop", "Rock"];

            Assert.Equal("Pop, Rock", draft.GenresText);
        }

        [Fact]
        public void ADraftWithoutGenresShowsADash() => Assert.Equal("-", CreateDraft().GenresText);

        static UploadDraftViewModel CreateDraft() =>
            new UploadDraftViewModel(new UploadAsset(
                "song.mp3", "mp3", "audio/mpeg", 3,
                () => Task.FromResult<Stream>(new MemoryStream())));
    }
}
