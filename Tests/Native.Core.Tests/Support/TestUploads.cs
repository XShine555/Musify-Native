using Native.Core.Models;

namespace Native.Core.Tests.Support;

/// <summary>Picker results with readable in-memory content. A size of zero models a file with no readable bytes.</summary>
public static class TestUploads
{
    public static UploadAsset Audio(string name = "song.mp3", long size = 3) =>
        new(name, "mp3", "audio/mpeg", size, Open(size));

    public static UploadAsset Cover(long size = 3, string name = "cover.png") =>
        new(name, "png", "image/png", size, Open(size));

    private static Func<Task<Stream>> Open(long size) =>
        () => Task.FromResult<Stream>(new MemoryStream(new byte[size]));
}
