using HiveShock.Hosting;
using HiveShock.Logging;

namespace HiveShock.Mobile;

/// <summary>Permisos que necesita el directo en segundo plano y si ya están concedidos.</summary>
/// <param name="Notifications">Puede enseñar la notificación fija (Android 13+ la pide).</param>
/// <param name="BatteryUnrestricted">El sistema no duerme la app para ahorrar batería.</param>
public sealed record BackgroundStatus(bool Notifications, bool BatteryUnrestricted)
{
    public static BackgroundStatus AllGood { get; } = new(true, true);

    public bool IsComplete => Notifications && BatteryUnrestricted;
}

/// <summary>Lo que enseña la notificación fija mientras hay directo.</summary>
public sealed record LiveNotificationState(bool Paused, string Text);

/// <summary>
/// Lo que la UI móvil necesita de cada plataforma (Android, iOS). Cada proyecto de arranque aporta la suya.
/// Los miembros con cuerpo son opcionales: una plataforma sin ese concepto (iOS) no tiene que implementarlos.
/// </summary>
public interface IMobileHost
{
    /// <summary>El puente de este proceso: uno solo, para que recrear la pantalla no corte TikTok ni Twitch.</summary>
    BridgeRuntime Runtime { get; }

    /// <summary>Abre la URL en el navegador del sistema.</summary>
    void OpenUrl(string url);

    /// <summary>Copia el texto al portapapeles.</summary>
    void CopyText(string text);

    /// <summary>Mantiene el puente vivo con la app en segundo plano (servicio en Android; en iOS, pantalla encendida).</summary>
    void StartKeepAlive();

    void StopKeepAlive();

    /// <summary>Estado de los permisos del segundo plano.</summary>
    BackgroundStatus GetBackgroundStatus() => BackgroundStatus.AllGood;

    /// <summary>Pide el permiso de notificaciones (diálogo del sistema).</summary>
    void RequestNotifications()
    {
    }

    /// <summary>Abre el ajuste del sistema para que no limite la batería de la app.</summary>
    void RequestBatteryExemption()
    {
    }

    /// <summary>Actualiza la notificación fija (pausa, texto).</summary>
    void UpdateLiveNotification(LiveNotificationState state)
    {
    }

    /// <summary>IPv4 del teléfono en la wifi (para que OBS en un PC llegue a los overlays). Null si no se sabe.</summary>
    string? LocalNetworkAddress() => null;
}

/// <summary>Punto de acceso a la <see cref="IMobileHost"/> registrada. El proyecto de arranque la asigna antes de crear la UI.</summary>
public static class MobileHost
{
    private static IMobileHost? _current;

    public static IMobileHost Current
    {
        get => _current ?? throw new InvalidOperationException("La plataforma móvil no se registró (MobileHost.Current).");
        set
        {
            _current = value;
            PlatformShell.UrlLauncher = value.OpenUrl;
        }
    }

    public static BridgeRuntime Runtime => Current.Runtime;

    /// <summary>
    /// El sistema cortó el servicio en segundo plano (Android 15+: tope de ~6 h). La UI debe dar el directo por
    /// terminado: el proceso ya no está protegido y puede morir en cualquier momento.
    /// </summary>
    public static event Action? KeepAliveLost;

    /// <summary>Se tocó una acción de la notificación fija: <c>pause</c>, <c>resume</c> o <c>stop</c>.</summary>
    public static event Action<string>? NotificationAction;

    public static void RaiseKeepAliveLost() => KeepAliveLost?.Invoke();

    public static void RaiseNotificationAction(string action) => NotificationAction?.Invoke(action);

    public static void OpenUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        try
        {
            Current.OpenUrl(url);
        }
        catch (Exception ex)
        {
            BridgeLog.Warn($"Navegador: {ex.Message}");
        }
    }

    public static void CopyText(string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            Current.CopyText(text);
        }
    }

    public static void StartKeepAlive() => Current.StartKeepAlive();

    public static void StopKeepAlive() => Current.StopKeepAlive();

    public static BackgroundStatus GetBackgroundStatus() => Safe(() => Current.GetBackgroundStatus(), BackgroundStatus.AllGood);

    public static void RequestNotifications() => Safe(() => Current.RequestNotifications());

    public static void RequestBatteryExemption() => Safe(() => Current.RequestBatteryExemption());

    public static void UpdateLiveNotification(LiveNotificationState state) => Safe(() => Current.UpdateLiveNotification(state));

    /// <summary>IPv4 del teléfono en la red local: la de la plataforma y, si no la da, la de las interfaces de red.</summary>
    public static string? LocalNetworkAddress() =>
        Safe(() => Current.LocalNetworkAddress(), null) ?? Safe(InterfaceAddress, null);

    private static string? InterfaceAddress()
    {
        var candidates = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up &&
                        n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses.Select(a => (n.Name, a.Address)))
            .Where(x => x.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                        !System.Net.IPAddress.IsLoopback(x.Address))
            .ToList();

        // La wifi (wlan*) antes que los datos móviles (rmnet*), que no sirven para la red de casa.
        return (candidates.FirstOrDefault(x => x.Name.StartsWith("wlan", StringComparison.OrdinalIgnoreCase)) is { Address: { } wifi }
                ? wifi
                : candidates.FirstOrDefault(x => IsPrivate(x.Address)).Address)?.ToString();
    }

    private static bool IsPrivate(System.Net.IPAddress address)
    {
        var b = address.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168);
    }

    private static void Safe(Action action) => Safe<object?>(() =>
    {
        action();
        return null;
    }, null);

    private static T Safe<T>(Func<T> action, T fallback)
    {
        try
        {
            return action();
        }
        catch (Exception ex)
        {
            BridgeLog.Warn($"Plataforma: {ex.Message}");
            return fallback;
        }
    }
}
