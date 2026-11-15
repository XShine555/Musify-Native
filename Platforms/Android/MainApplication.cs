using System;
using Android.App;
using Android.Runtime;
using Avalonia.Android;
using Native;

namespace Native.Platforms.Android;

[Application]
public class MainApplication : AvaloniaAndroidApplication<App>
{
    public MainApplication(IntPtr javaReference, JniHandleOwnership transfer)
        : base(javaReference, transfer)
    {
    }
}
