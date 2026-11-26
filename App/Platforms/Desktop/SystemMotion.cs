using System.Runtime.InteropServices;

namespace Musify.Native.Platforms.Desktop
{
    static class SystemMotion
    {
        const uint GetClientAreaAnimation = 0x1042;

        public static bool AreAnimationsEnabled()
        {
            if (OperatingSystem.IsWindows())
                return !SystemParametersInfo(GetClientAreaAnimation, 0, out var enabled, 0) || enabled;

            if (OperatingSystem.IsMacOS())
            {
                var workspace = SendMessage(GetClass("NSWorkspace"), GetSelector("sharedWorkspace"));
                return SendBooleanMessage(workspace, GetSelector("accessibilityDisplayShouldReduceMotion")) == 0;
            }

            return true;
        }

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SystemParametersInfo(
            uint action,
            uint parameter,
            [MarshalAs(UnmanagedType.Bool)] out bool value,
            uint flags);

        [DllImport(
            "/usr/lib/libobjc.A.dylib",
            EntryPoint = "objc_getClass",
            CharSet = CharSet.Ansi,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true)]
        static extern nint GetClass(string name);

        [DllImport(
            "/usr/lib/libobjc.A.dylib",
            EntryPoint = "sel_registerName",
            CharSet = CharSet.Ansi,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true)]
        static extern nint GetSelector(string name);

        [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
        static extern nint SendMessage(nint receiver, nint selector);

        [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
        static extern byte SendBooleanMessage(nint receiver, nint selector);
    }
}
