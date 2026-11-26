using Avalonia;
using Avalonia.Animation.Easings;
using NativeApp = Musify.Native.App.App;
#if ANDROID
using Musify.Native.Platforms.Android;
#else
using Musify.Native.Platforms.Desktop;
#endif

namespace Musify.Native.Shared.Behaviors
{
    public static class MotionSettings
    {
        public static bool IsEnabled => Application.Current is not NativeApp app || app.AreAnimationsEnabled;

        public static TimeSpan Fast { get; } = TimeSpan.FromMilliseconds(120);

        public static TimeSpan Base { get; } = TimeSpan.FromMilliseconds(200);

        public static TimeSpan Slow { get; } = TimeSpan.FromMilliseconds(320);

        public static SplineEasing EaseIn { get; } = new SplineEasing(0.4, 0, 1, 1);

        public static SplineEasing EaseOut { get; } = new SplineEasing(0.2, 0.8, 0.2, 1);

        public static SplineEasing Standard { get; } = new SplineEasing(0.4, 0, 0.2, 1);

        internal static bool ReadSystemPreference() => SystemMotion.AreAnimationsEnabled();
    }
}
