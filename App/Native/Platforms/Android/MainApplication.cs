using System;
using Android.App;
using Android.Runtime;
using Avalonia.Android;
using NativeApplication = Native.App.App;

namespace Native.Platforms.Android
{
    [Application]
    public class MainApplication : AvaloniaAndroidApplication<NativeApplication>
    {
        public MainApplication(IntPtr javaReference, JniHandleOwnership transfer)
            : base(javaReference, transfer)
        {
        }
    }
}
