using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.Tests.Support
{
    /// <summary>Picker results with readable in-memory content. A size of zero models a file with no readable bytes.</summary>
    public static class TestUploads
    {
        public static UploadAsset Audio(string name, long size) =>
            new UploadAsset(name, "mp3", "audio/mpeg", size, Open(size));

        public static UploadAsset Cover(long size, string name) =>
            new UploadAsset(name, "png", "image/png", size, Open(size));

        static Func<Task<Stream>> Open(long size) =>
            () => Task.FromResult<Stream>(new MemoryStream(new byte[size]));
    }
}
