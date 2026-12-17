namespace Musify.Native.Shared.Components.Skeletons
{
    // Item sources that repeat a skeleton row or card as many times as the web does.
    public static class SkeletonRows
    {
        public static IReadOnlyList<int> Two { get; } = [0, 1];

        public static IReadOnlyList<int> Three { get; } = [0, 1, 2];

        public static IReadOnlyList<int> Four { get; } = [0, 1, 2, 3];

        public static IReadOnlyList<int> Six { get; } = [0, 1, 2, 3, 4, 5];

        public static IReadOnlyList<int> Eight { get; } = [0, 1, 2, 3, 4, 5, 6, 7];
    }
}
