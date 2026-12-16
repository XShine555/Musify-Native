namespace Musify.Native.Core.Shared
{
    public interface IRandomSource
    {
        // A number from 0 up to, but not including, exclusiveMaximum.
        int Next(int exclusiveMaximum);
    }
}
