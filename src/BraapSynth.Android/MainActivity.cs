using Android.App;
using Android.Content.PM;
using Android.Runtime;
using Android.Views;
using Avalonia;
using Avalonia.Android;

namespace BraapSynth.Android;

[Activity(Label = "BraapSynth", Theme = "@style/BraapSynth", Icon = "@mipmap/icon", MainLauncher = true, Exported = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode
                         | ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout)]
public class MainActivity : AvaloniaMainActivity
{
    protected override void OnCreate(global::Android.OS.Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        // Both throttle hands are busy, so the screen must not go dark.
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
    }

    protected override void OnStop()
    {
        (Avalonia.Application.Current as App.App)?.View?.Pause();
        base.OnStop();
    }
}

[Application(Label = "BraapSynth")]
public class BraapSynthApplication(IntPtr handle, JniHandleOwnership ownership)
    : AvaloniaAndroidApplication<App.App>(handle, ownership)
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) =>
        base.CustomizeAppBuilder(builder).WithInterFont();
}
