using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Provider;
using HiveShock.Logging;
using HiveShock.Mobile;

namespace HiveShock.Android;

/// <summary>
/// Permisos del directo en segundo plano. Ya no se piden al abrir la app: la UI enseña para qué sirven y los pide
/// cuando el usuario quiere (Ajustes) o cuando de verdad hacen falta (al conectar).
/// </summary>
internal static class AndroidLivePermissions
{
    public const int NotifyRequest = 1001;

    public static BackgroundStatus Status(Context context)
    {
        var notifications = !OperatingSystem.IsAndroidVersionAtLeast(33) ||
                            context.CheckSelfPermission(Manifest.Permission.PostNotifications) == Permission.Granted;
        var battery = true;
        if (OperatingSystem.IsAndroidVersionAtLeast(23) &&
            context.GetSystemService(Context.PowerService) is PowerManager pm && context.PackageName is { } package)
        {
            battery = pm.IsIgnoringBatteryOptimizations(package);
        }

        return new BackgroundStatus(notifications, battery);
    }

    public static void RequestNotifications(global::Android.App.Activity activity)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33) ||
            activity.CheckSelfPermission(Manifest.Permission.PostNotifications) == Permission.Granted)
        {
            return;
        }

        activity.RequestPermissions([Manifest.Permission.PostNotifications], NotifyRequest);
    }

    public static void RequestBatteryExemption(global::Android.App.Activity activity)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(23) || activity.PackageName is null)
        {
            return;
        }

        try
        {
            var intent = new Intent(Settings.ActionRequestIgnoreBatteryOptimizations);
            intent.SetData(global::Android.Net.Uri.Parse($"package:{activity.PackageName}"));
            activity.StartActivity(intent);
        }
        catch (Exception ex)
        {
            // Algunos fabricantes no exponen ese diálogo: se abre la lista general de optimización.
            BridgeLog.Warn($"Exención de batería: {ex.Message}");
            try
            {
                activity.StartActivity(new Intent(Settings.ActionIgnoreBatteryOptimizationSettings));
            }
            catch (Exception inner)
            {
                BridgeLog.Warn($"Ajustes de batería: {inner.Message}");
            }
        }
    }
}
