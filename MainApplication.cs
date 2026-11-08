using System;
using Android.App;
using Android.Runtime;
using Avalonia.Android;

namespace Native;

[Application]
public class MainApplication : AvaloniaAndroidApplication<App>
{
    public MainApplication(IntPtr javaReference, JniHandleOwnership transfer)
        : base(javaReference, transfer)
    {
    }
}
