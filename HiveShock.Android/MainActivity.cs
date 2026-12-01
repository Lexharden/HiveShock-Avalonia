using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Avalonia.Android;

namespace HiveShock.Android;

[Activity(
    Label = "HiveShock",
    Theme = "@style/MyTheme.NoActionBar",
    Icon = "@drawable/icon",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    WindowSoftInputMode = global::Android.Views.SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public class MainActivity : AvaloniaMainActivity
{
    /// <summary>Se acaba de responder a un permiso (la UI vuelve a mirar el estado del segundo plano).</summary>
    public static event Action? PermissionsChanged;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        AndroidHost.CurrentActivity = this;
    }

    protected override void OnResume()
    {
        base.OnResume();
        AndroidHost.CurrentActivity = this;
    }

    protected override void OnDestroy()
    {
        if (ReferenceEquals(AndroidHost.CurrentActivity, this))
        {
            AndroidHost.CurrentActivity = null;
        }

        base.OnDestroy();
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, [GeneratedEnum] Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        PermissionsChanged?.Invoke();
    }
}
