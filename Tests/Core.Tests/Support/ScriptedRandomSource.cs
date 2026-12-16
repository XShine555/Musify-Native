using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Tests.Support
{
    // Answers with the given numbers in turn, each limited to the range that was asked for.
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
