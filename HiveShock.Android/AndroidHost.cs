using Android.App;
using HiveShock.Hosting;
using HiveShock.Mobile;

namespace HiveShock.Android;

/// <summary>Plataforma Android para la UI móvil compartida: reutiliza el puente único, los intents y el servicio en primer plano.</summary>
internal sealed class AndroidHost : IMobileHost
{
    public static AndroidHost Instance { get; } = new();

    /// <summary>La Activity visible (los diálogos de permisos la necesitan). La pone <see cref="MainActivity"/>.</summary>
    public static Activity? CurrentActivity { get; set; }

    public BridgeRuntime Runtime => AndroidBridge.Shared;

    public void OpenUrl(string url) => AndroidIntents.OpenUrl(url);

    public void CopyText(string text) => AndroidIntents.CopyText(text);

    public void StartKeepAlive() => BridgeKeepAliveService.Start();

    public void StopKeepAlive() => BridgeKeepAliveService.Stop();

    public BackgroundStatus GetBackgroundStatus() =>
        AndroidLivePermissions.Status(CurrentActivity ?? global::Android.App.Application.Context);

    public void RequestNotifications()
    {
        if (CurrentActivity is { } activity)
        {
            AndroidLivePermissions.RequestNotifications(activity);
        }
    }

    public void RequestBatteryExemption()
    {
        if (CurrentActivity is { } activity)
        {
            AndroidLivePermissions.RequestBatteryExemption(activity);
        }
    }

    public void UpdateLiveNotification(LiveNotificationState state) => BridgeKeepAliveService.Update(state);

    /// <summary>La IPv4 de la red activa (wifi o ethernet) según Android; los datos móviles no cuentan.</summary>
    public string? LocalNetworkAddress()
    {
        var context = global::Android.App.Application.Context;
        if (context.GetSystemService(global::Android.Content.Context.ConnectivityService) is not global::Android.Net.ConnectivityManager cm ||
            cm.ActiveNetwork is not { } network)
        {
            return null;
        }

        var caps = cm.GetNetworkCapabilities(network);
        if (caps == null || !(caps.HasTransport(global::Android.Net.TransportType.Wifi) ||
                              caps.HasTransport(global::Android.Net.TransportType.Ethernet)))
        {
            return null;
        }

        return cm.GetLinkProperties(network)?.LinkAddresses
            .Select(a => a.Address)
            .OfType<Java.Net.Inet4Address>()
            .Select(a => a.HostAddress)
            .FirstOrDefault(a => !string.IsNullOrEmpty(a) && a != "127.0.0.1");
    }
}
