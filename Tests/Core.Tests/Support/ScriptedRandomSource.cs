using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class ScriptedRandomSource(params int[] values) : IRandomSource
    {
        int _next;

        public int Next(int exclusiveMaximum)
        {
            var value = values.Length == 0 ? 0 : values[_next++ % values.Length];

            return value % exclusiveMaximum;
        }
    }
}
