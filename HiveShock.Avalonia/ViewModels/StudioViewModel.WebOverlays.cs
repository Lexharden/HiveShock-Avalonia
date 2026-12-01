using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>Inicio · overlays web para OBS («Fuente de navegador»): servidor local, puerto y direcciones.</summary>
public sealed partial class StudioViewModel
{
    private void LoadWebPrefs()
    {
        _loading = true;
        WebOverlayEnabled = _shell.Prefs.WebOverlayEnabled;
        WebOverlayLan = _shell.Prefs.WebOverlayLan;
        WebOverlayPortText = _shell.Prefs.ResolveWebOverlayPort().ToString();
        WebOverlayDomain = _shell.Prefs.WebOverlayDomain ?? "";
        WebOverlayUseDomain = _shell.Prefs.WebOverlayUseDomain;
        _loading = false;
        RefreshWebStatus();
    }

    [ObservableProperty] private bool _webOverlayEnabled = true;
    [ObservableProperty] private bool _webOverlayLan;
    [ObservableProperty] private string _webOverlayPortText = "7878";
    [ObservableProperty] private string _webOverlayStatus = "";
    [ObservableProperty] private bool _webOverlayRunning;
    [ObservableProperty] private string _counterUrl = "";
    [ObservableProperty] private string _giftsUrl = "";
    [ObservableProperty] private string _goalsUrl = "";
    [ObservableProperty] private string _alertsUrl = "";
    [ObservableProperty] private string _twitchAlertsUrl = "";
    [ObservableProperty] private string _twitchBoardUrl = "";

    [ObservableProperty] private string _webOverlayDomain = "";
    [ObservableProperty] private bool _webOverlayUseDomain;
    [ObservableProperty] private string _webOverlayDomainStatus = "";
    [ObservableProperty] private bool _webOverlayDomainOk;
    [ObservableProperty] private bool _webOverlayDomainWarn;
    [ObservableProperty] private bool _checkingDomain;

    /// <summary>El dominio tal como se usará (sin http://, ruta ni puerto), o "" si no es válido.</summary>
    public string WebOverlayDomainClean => HiveShock.Overlays.OverlayHost.Normalize(WebOverlayDomain);

    partial void OnWebOverlayDomainChanged(string value)
    {
        OnPropertyChanged(nameof(WebOverlayDomainClean));
        WebOverlayDomainOk = false;
        WebOverlayDomainWarn = false;
        WebOverlayDomainStatus = value.Trim().Length > 0 && WebOverlayDomainClean.Length == 0
            ? "No es un dominio válido (p. ej. overlays.midominio.com)."
            : "";
        PersistDomain();
    }

    partial void OnWebOverlayUseDomainChanged(bool value) => PersistDomain();

    /// <summary>Guarda el dominio y rehace las direcciones (no hace falta reiniciar el servidor).</summary>
    private void PersistDomain()
    {
        if (_loading)
        {
            return;
        }

        _shell.Prefs.WebOverlayDomain = WebOverlayDomain.Trim();
        _shell.Prefs.WebOverlayUseDomain = WebOverlayUseDomain;
        _shell.Prefs.Save();
        RefreshWebStatus();
    }

    /// <summary>Resuelve el dominio y avisa si no apunta a este equipo (nube de Cloudflare activa, sin propagar…).</summary>
    [RelayCommand]
    private async Task CheckDomainAsync()
    {
        var host = WebOverlayDomainClean;
        if (host.Length == 0)
        {
            WebOverlayDomainStatus = "Escribe primero un dominio válido.";
            return;
        }

        CheckingDomain = true;
        WebOverlayDomainOk = false;
        WebOverlayDomainWarn = false;
        WebOverlayDomainStatus = $"Comprobando {host}…";
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            var (result, addresses) = await HiveShock.Overlays.OverlayHost.CheckAsync(host, cts.Token);
            var list = string.Join(", ", addresses.Select(a => a.ToString()));
            switch (result)
            {
                case HiveShock.Overlays.OverlayHost.Check.ThisMachine:
                    WebOverlayDomainOk = true;
                    WebOverlayDomainStatus = $"Listo: {host} apunta a este equipo ({list}).";
                    break;
                case HiveShock.Overlays.OverlayHost.Check.Elsewhere:
                    WebOverlayDomainWarn = true;
                    WebOverlayDomainStatus =
                        $"{host} apunta a {list}, no a este equipo. Si usas Cloudflare, deja la nube en gris (solo DNS) y el registro A en 127.0.0.1.";
                    break;
                default:
                    WebOverlayDomainWarn = true;
                    WebOverlayDomainStatus =
                        $"{host} no resuelve. Puede que aún no se haya propagado, o que tu router bloquee dominios que apuntan a 127.0.0.1 (protección «DNS rebinding»).";
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            WebOverlayDomainWarn = true;
            WebOverlayDomainStatus = "La comprobación tardó demasiado. Revisa tu conexión e inténtalo otra vez.";
        }
        finally
        {
            CheckingDomain = false;
        }
    }

    partial void OnWebOverlayEnabledChanged(bool value) => ApplyWeb();

    partial void OnWebOverlayLanChanged(bool value) => ApplyWeb();

    [RelayCommand]
    private void ApplyWeb()
    {
        if (_loading)
        {
            return;
        }

        if (!int.TryParse(WebOverlayPortText.Trim(), out var port) || port is < 1024 or > 65535)
        {
            WebOverlayStatus = "El puerto debe estar entre 1024 y 65535.";
            return;
        }

        _shell.Prefs.WebOverlayEnabled = WebOverlayEnabled;
        _shell.Prefs.WebOverlayLan = WebOverlayLan;
        _shell.Prefs.WebOverlayPort = port;
        _shell.Prefs.Save();
        _shell.Overlays.StartWeb(_shell.Prefs);
        _shell.Overlays.PublishWeb(
            _shell.Prefs, _shell.Runtime.DeathCounter, _shell.Gifts.Models, _shell.Runtime.Goals.Snapshots());
        RefreshWebStatus();
    }

    public void RefreshWebStatus()
    {
        var web = _shell.Overlays.Web;
        WebOverlayRunning = web.IsRunning;
        if (!WebOverlayEnabled)
        {
            WebOverlayStatus = "Desactivado.";
        }
        else if (!web.IsRunning)
        {
            WebOverlayStatus = $"No se pudo abrir el puerto {WebOverlayPortText}: está ocupado. Prueba con otro número y pulsa Aplicar.";
        }
        else
        {
            WebOverlayStatus = web.AllowLan
                ? "Activo en la red local. Solo funciona con la clave que lleva la dirección: no la compartas."
                : "Activo solo en este equipo.";
        }

        if (web.IsRunning && _shell.Prefs.ResolveWebOverlayDomain() is { } domain)
        {
            WebOverlayStatus += $" Las direcciones usan {domain}.";
        }

        // El dominio propio manda: es lo que el usuario quiere pegar en OBS (él decide a dónde apunta).
        var host = _shell.Prefs.ResolveWebOverlayDomain() ?? (web.AllowLan ? LanAddress() : null);
        CounterUrl = web.IsRunning ? web.UrlFor("contador", host) : "";
        GiftsUrl = web.IsRunning ? web.UrlFor("regalos", host) : "";
        GoalsUrl = web.IsRunning ? web.UrlFor("metas", host) : "";
        AlertsUrl = web.IsRunning ? web.UrlFor("alertas", host) : "";
        TwitchAlertsUrl = web.IsRunning ? web.UrlFor("twitch", host) : "";
        TwitchBoardUrl = web.IsRunning ? web.UrlFor("twitch-panel", host) : "";
    }

    private static string? LanAddress()
    {
        try
        {
            return System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up &&
                            n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Select(a => a.Address)
                .FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                ?.ToString();
        }
        catch (Exception)
        {
            return null;
        }
    }

    [RelayCommand]
    private async Task CopyUrlAsync(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        await _shell.Overlays.CopyAsync(url);
        WebOverlayStatus = "Dirección copiada. En OBS: Fuentes → + → Navegador → pega la dirección.";
    }

    [RelayCommand]
    private void TestAlert()
    {
        _shell.Overlays.PushAlert("gift", "Espectador", "Rosa", 3, null, 1);
        _shell.Overlays.PushAlert("follow", "Espectador", "", 1, null, null);
    }
}
