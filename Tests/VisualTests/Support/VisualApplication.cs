using NativeApplication = Musify.Native.App.App;

namespace Musify.Native.VisualTests.Support
{
    sealed class VisualApplication : NativeApplication
    {
        public override bool ArePageTransitionsEnabled => false;
    }
}
