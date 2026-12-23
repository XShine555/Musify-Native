namespace Musify.Native.Core.Shared
{
    public static class FileAccessFailure
    {
        public static bool IsFileAccessFailure(this Exception exception) =>
            exception is IOException || exception is UnauthorizedAccessException;
    }
}
