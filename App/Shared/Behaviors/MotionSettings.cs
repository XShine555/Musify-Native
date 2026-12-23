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

        public static bool ArePageTransitionsEnabled => Application.Current is not NativeApp app || app.ArePageTransitionsEnabled;

        public static TimeSpan Fast { get; } = TimeSpan.FromMilliseconds(90);

        public static TimeSpan Base { get; } = TimeSpan.FromMilliseconds(150);

        public static TimeSpan Slow { get; } = TimeSpan.FromMilliseconds(220);

        public static TimeSpan Page { get; } = TimeSpan.FromMilliseconds(260);

        public static TimeSpan Tab { get; } = TimeSpan.FromMilliseconds(140);

        public static TimeSpan Sheet { get; } = TimeSpan.FromMilliseconds(260);

        public static TimeSpan SheetExit { get; } = TimeSpan.FromMilliseconds(170);

        public static SplineEasing EaseIn { get; } = new SplineEasing(0.4, 0, 1, 1);

        public static SplineEasing EaseOut { get; } = new SplineEasing(0.2, 0.8, 0.2, 1);

        public static SplineEasing EmphasizedDecelerate { get; } = new SplineEasing(0.05, 0.7, 0.1, 1);

        public static SplineEasing EmphasizedAccelerate { get; } = new SplineEasing(0.3, 0, 0.8, 0.15);

        public static SplineEasing Standard { get; } = new SplineEasing(0.4, 0, 0.2, 1);

        internal static bool ReadSystemPreference() => SystemMotion.AreAnimationsEnabled();
    }
}
