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
        WebOverlayUseDomain = _shell.Prefs.WebOverlayUseOfficialDomain;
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

    [ObservableProperty] private bool _webOverlayUseDomain = true;
    [ObservableProperty] private string _webOverlayDomainStatus = "";
    [ObservableProperty] private bool _webOverlayDomainOk;
    [ObservableProperty] private bool _webOverlayDomainWarn;
    [ObservableProperty] private bool _checkingDomain;

    /// <summary>El dominio de HiveShock para las direcciones (el mismo para todos).</summary>
    public string WebOverlayDomain => HiveShock.Overlays.OverlayHost.Domain;

    partial void OnWebOverlayUseDomainChanged(bool value) => PersistDomain();

    /// <summary>Guarda el dominio y rehace las direcciones (no hace falta reiniciar el servidor).</summary>
    private void PersistDomain()
    {
        if (_loading)
        {
            return;
        }

        _shell.Prefs.WebOverlayUseOfficialDomain = WebOverlayUseDomain;
        _shell.Prefs.Save();
        RefreshWebStatus();
    }

    /// <summary>Resuelve el dominio y avisa si no apunta a este equipo (nube de Cloudflare activa, sin propagar…).</summary>
    [RelayCommand]
    private async Task CheckDomainAsync()
    {
        var host = WebOverlayDomain;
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
                        $"{host} apunta a {list}, no a este equipo. Desactiva el dominio y usa la dirección con la IP.";
                    break;
                default:
                    WebOverlayDomainWarn = true;
                    WebOverlayDomainStatus =
                        $"{host} no responde en tu red. Puede que tu router o tu DNS bloqueen dominios que apuntan a 127.0.0.1 (protección «DNS rebinding»): desactiva el dominio y usa la dirección con la IP.";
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

        // El dominio apunta a 127.0.0.1: con la red local activada se usa la IP del equipo (si no, otro PC no llega).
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

    /// <summary>Guarda todos los diseños de los overlays en un archivo (para la app móvil u otro equipo).</summary>
    [RelayCommand]
    private async Task ExportDesignsAsync()
    {
        var path = await _shell.Dialogs.PickSaveJsonAsync("Exportar diseños de los overlays", "diseños" + HiveShock.Overlays.OverlayDesignPackage.FileExtension);
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            await File.WriteAllTextAsync(path, _shell.Prefs.ToOverlayPackage().ToJson());
            WebOverlayStatus = $"Diseños exportados a {Path.GetFileName(path)}. En el móvil: Ajustes → Overlays → Importar.";
        }
        catch (Exception ex)
        {
            _shell.Dialogs.Error("No se pudo exportar", ex.Message);
        }
    }

    /// <summary>Carga un archivo de diseños (de aquí o del móvil) y lo aplica a todos los overlays.</summary>
    [RelayCommand]
    private async Task ImportDesignsAsync()
    {
        var path = await _shell.Dialogs.PickOpenJsonAsync("Importar diseños de los overlays");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        string json;
        try
        {
            json = await File.ReadAllTextAsync(path);
        }
        catch (Exception ex)
        {
            _shell.Dialogs.Error("No se pudo leer el archivo", ex.Message);
            return;
        }

        if (!HiveShock.Overlays.OverlayDesignPackage.TryParse(json, out var package, out var error))
        {
            _shell.Dialogs.Warn("No se pudo importar", error);
            return;
        }

        if (!await _shell.Dialogs.ConfirmAsync("Importar diseños",
                "Se cambiarán el aspecto y el diseño de todos los overlays por los del archivo. ¿Seguir?"))
        {
            return;
        }

        _shell.Prefs.ApplyOverlayPackage(package);
        _shell.Prefs.Save();
        LoadDeathPrefs();
        LoadGiftBoardPrefs();
        CounterDesigner.Load();
        GoalDesigner.Load();
        AlertDesigner.Load();
        TwitchAlertDesigner.Load();
        TwitchBoardDesigner.Load();
        _shell.Overlays.RefreshLook(_shell.Prefs, _shell.Runtime.DeathCounter, _shell.Gifts.Models);
        _shell.Overlays.RefreshGiftBoard(_shell.Prefs, _shell.Gifts.Models);
        _shell.Overlays.RefreshDesigns(_shell.Prefs);
        RefreshOverlayPreviews();
        WebOverlayStatus = "Diseños importados.";
    }

    [RelayCommand]
    private void TestAlert()
    {
        _shell.Overlays.PushAlert("gift", "Espectador", "Rosa", 3, null, 1);
        _shell.Overlays.PushAlert("follow", "Espectador", "", 1, null, null);
    }
}
