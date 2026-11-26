using Android.Animation;
using Android.App;
using Android.Provider;

namespace Musify.Native.Platforms.Android
{
    static class SystemMotion
    {
        public static bool AreAnimationsEnabled()
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(26))
                return ValueAnimator.AreAnimatorsEnabled();

            return Settings.Global.GetFloat(Application.Context.ContentResolver, "animator_duration_scale", 1) > 0;
        }
    }
}
