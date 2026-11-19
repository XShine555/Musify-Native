using System;
using Android.App;
using Android.Runtime;
using Avalonia.Android;
using NativeApplication = Musify.Native.App.App;

namespace Musify.Native.Platforms.Android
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
