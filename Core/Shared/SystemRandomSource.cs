namespace Musify.Native.Core.Shared
{
    public sealed class SystemRandomSource : IRandomSource
    {
        public int Next(int exclusiveMaximum) => Random.Shared.Next(exclusiveMaximum);
    }
}
