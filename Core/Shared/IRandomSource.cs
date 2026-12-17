namespace Musify.Native.Core.Shared
{
    public interface IRandomSource
    {
        int Next(int exclusiveMaximum);
    }
}
