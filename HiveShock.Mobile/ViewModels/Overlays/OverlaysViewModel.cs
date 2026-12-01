using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Hosting;
using HiveShock.Logging;
using HiveShock.Overlays;

namespace HiveShock.Mobile.ViewModels.Overlays;

/// <summary>Un overlay de la lista: su página web, para qué sirve y su dirección para OBS.</summary>
public sealed partial class OverlayEntry : ObservableObject
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public Geometry? Icon { get; init; }

    [ObservableProperty] private string _url = "";

    public bool HasUrl => Url.Length > 0;

    partial void OnUrlChanged(string value) => OnPropertyChanged(nameof(HasUrl));
}

/// <summary>
/// Overlays para OBS desde el móvil: el servidor local (el mismo de escritorio, en Core), sus direcciones y los
/// diseños de los seis overlays. Lo que pasa en el directo (regalos, metas, contador, bits y canjes) se publica al
/// momento a las fuentes de navegador conectadas. El dibujo lo hace la página web: aquí no se pinta ningún overlay.
/// </summary>
public sealed partial class OverlaysViewModel : ObservableObject, IDisposable
{
    public const string KeyLook = "look";
    public const string KeyAlerts = "alertas";
    public const string KeyGifts = "regalos";
    public const string KeyGoals = "metas";
    public const string KeyCounter = "contador";
    public const string KeyTwitch = "twitch";
    public const string KeyTwitchBoard = "twitch-panel";

    private readonly MainViewModel _shell;
    private readonly OverlayFeed _feed;
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private readonly DispatcherTimer _watchTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly DispatcherTimer _sampleTimer = new() { Interval = TimeSpan.FromSeconds(8) };
    private bool _loading;

    public OverlaysViewModel(MainViewModel shell)
    {
        _shell = shell;
        _feed = new OverlayFeed(Web, key => Runtime.Catalog.FindByKey(key) is { } found
            ? new OverlayGiftRef(found.PrimaryName is { Length: > 0 } n ? n : found.DisplayName, found.ImagePath)
            : null);
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            Prefs.Save();
        };
        _watchTimer.Tick += (_, _) => Watch();
        _sampleTimer.Tick += (_, _) =>
        {
            _sampleTimer.Stop();
            _feed.SetTwitchTally(Prefs.ResolveTwitchTally());
        };

        Entries =
        [
            Entry(KeyAlerts, "Alertas", "Regalos y seguidores de TikTok, con su imagen y confeti en los grandes.", "Icon.Bolt"),
            Entry(KeyGifts, "Panel de regalos", "Los regalos que activan efectos, con su precio, y un guiño al recibirlos.", "Icon.Gift"),
            Entry(KeyGoals, "Metas", "Barras de progreso de las metas de regalos.", "Icon.Target"),
            Entry(KeyCounter, "Contador", "Muertes o vidas del juego, con su animación al cambiar.", "Icon.Heart"),
            Entry(KeyTwitch, "Alertas de Twitch", "Bits y canjes de puntos del canal, con el color de cada nivel de bits.", "Icon.Twitch"),
            Entry(KeyTwitchBoard, "Panel de Twitch", "Meta de bits, top de quien más bits envía y últimos canjes.", "Icon.Gem"),
        ];

        _loading = true;
        _enabled = Prefs.OverlayServerEnabled;
        _lan = Prefs.OverlayLan;
        _useDomain = Prefs.OverlayUseDomain;
        _portText = Prefs.ResolveOverlayPort().ToString();
        _loading = false;

        Runtime.DeathCounter.Changed += OnCounterChanged;
        Runtime.Goals.Changed += OnGoalsChanged;
        Runtime.Overlay.AlertRaised += OnAlert;
        Runtime.Overlay.GiftReceived += OnGiftHit;
        Runtime.Overlay.TwitchRaised += OnTwitch;
        Runtime.RulesChanged += OnRulesChanged;
        Runtime.ProfileChanged += OnRulesChanged;

        Restart();
    }

    private BridgeRuntime Runtime => _shell.Runtime;
    private Services.MobilePreferences Prefs => _shell.Prefs;

    /// <summary>El servidor de las fuentes de navegador (Core).</summary>
    public WebOverlayServer Web { get; } = new();

    public ObservableCollection<OverlayEntry> Entries { get; }

    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private bool _lan;
    [ObservableProperty] private bool _useDomain;
    [ObservableProperty] private string _portText = "7878";
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _statusWarn;
    [ObservableProperty] private string _address = "";
    [ObservableProperty] private string _clientsText = "";
    [ObservableProperty] private bool _confirmingTallyReset;

    public string Domain => OverlayHost.Domain;

    /// <summary>Sin red local las direcciones pueden ir con el dominio (lo usan apps del propio teléfono).</summary>
    public bool ShowDomainOption => !Lan;

    public string TallySummary
    {
        get
        {
            var tally = Prefs.ResolveTwitchTally();
            return tally.BitsTotal == 0 && tally.Redeems.Count == 0
                ? "Sin bits ni canjes en esta sesión."
                : $"{tally.BitsTotal:N0} bits · {tally.Redeems.Count} canjes recientes";
        }
    }

    // ------------------------------------------------------------------ servidor

    partial void OnEnabledChanged(bool value) => ApplyServer();

    partial void OnLanChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowDomainOption));
        ApplyServer();
    }

    partial void OnUseDomainChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        Prefs.OverlayUseDomain = value;
        Prefs.Save();
        RefreshUrls();
    }

    private void ApplyServer()
    {
        if (_loading)
        {
            return;
        }

        Prefs.OverlayServerEnabled = Enabled;
        Prefs.OverlayLan = Lan;
        Prefs.Save();
        Restart();
    }

    [RelayCommand]
    private void ApplyPort()
    {
        if (!int.TryParse(PortText.Trim(), out var port) || port is < 1024 or > 65535)
        {
            Status = "El puerto debe ser un número entre 1024 y 65535.";
            StatusWarn = true;
            return;
        }

        Prefs.OverlayPort = port;
        Prefs.Save();
        Restart();
        _shell.Toast(IsRunning ? $"Overlays en el puerto {port}." : $"El puerto {port} está ocupado.", error: !IsRunning);
    }

    /// <summary>(Re)arranca el servidor con los ajustes guardados y le manda todo el estado.</summary>
    private void Restart()
    {
        Web.Stop();
        if (Enabled)
        {
            var lan = Prefs.OverlayLan;
            if (!Web.Start(Prefs.ResolveOverlayPort(), lan, lan ? Prefs.EnsureOverlayToken() : null))
            {
                BridgeLog.Warn($"Overlays: el puerto {Prefs.ResolveOverlayPort()} está ocupado.");
            }
            else
            {
                PublishAll();
            }
        }

        IsRunning = Web.IsRunning;
        if (IsRunning)
        {
            _watchTimer.Start();
        }
        else
        {
            _watchTimer.Stop();
        }

        RefreshAddress();
    }

    /// <summary>Vuelve a mirar la IP de la wifi (puede cambiar) y rehace las direcciones y el estado.</summary>
    public void RefreshAddress()
    {
        Address = IsRunning && Lan ? MobileHost.LocalNetworkAddress() ?? "" : "";
        RefreshUrls();
    }

    private void Watch()
    {
        var count = Web.ClientCount;
        ClientsText = count switch
        {
            0 => "Ninguna fuente conectada todavía.",
            1 => "1 fuente de navegador conectada.",
            _ => $"{count} fuentes de navegador conectadas.",
        };
        if (Lan && (MobileHost.LocalNetworkAddress() ?? "") != Address)
        {
            RefreshAddress();
        }
    }

    private void RefreshUrls()
    {
        string? host = null;
        var ready = IsRunning;
        if (IsRunning && Lan)
        {
            host = Address.Length > 0 ? Address : null;
            ready = host != null;
        }
        else if (IsRunning && UseDomain)
        {
            host = OverlayHost.Domain;
        }

        foreach (var entry in Entries)
        {
            entry.Url = ready ? Web.UrlFor(entry.Key, host) : "";
        }

        StatusWarn = Enabled && !ready;
        Status = !Enabled ? "Apagado. Enciéndelo para usar los overlays en OBS."
            : !IsRunning ? $"No se pudo abrir el puerto {Prefs.ResolveOverlayPort()}: está ocupado. Prueba con otro."
            : Lan && !ready ? "Conecta el teléfono a la wifi: OBS llega a los overlays por la red de casa."
            : Lan ? $"Activo en la wifi ({Address}). En el PC, OBS tiene que estar en la misma red."
            : "Activo solo para las apps de este teléfono.";
        if (!IsRunning)
        {
            ClientsText = "";
        }
        else
        {
            Watch();
        }
    }

    [RelayCommand]
    private void Copy(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        MobileHost.CopyText(url);
        _shell.Toast("Dirección copiada. En OBS: Fuentes → + → Navegador → pégala en URL.");
    }

    // ------------------------------------------------------------------ publicar

    private OverlayDesignPackage Package => Prefs.ResolveOverlays();

    private bool Lives => Runtime.DeathCounter.Mode == DeathCounterMode.Lives;

    /// <summary>Todo el estado a las páginas abiertas (al arrancar, al cambiar de juego o tras importar diseños).</summary>
    public void PublishAll()
    {
        if (!Web.IsRunning)
        {
            return;
        }

        PublishDesigns();
        _feed.SetGifts(_shell.Gifts.Rows.Select(r => r.Model));
        _feed.SetGoals(Runtime.Goals.Snapshots());
        _feed.SetTwitchTally(Prefs.ResolveTwitchTally());
        _feed.SetTwitchMenu(Runtime.TwitchMenu());
    }

    /// <summary>Se guardaron las reglas o cambió el juego: la tabla de efectos de Twitch se rehace.</summary>
    private void OnRulesChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        OnPropertyChanged(nameof(MenuSummary));
        if (Web.IsRunning)
        {
            _feed.SetTwitchMenu(Runtime.TwitchMenu());
        }
    });

    /// <summary>Lo que sale en «Bits y efectos» del panel de Twitch (de las reglas de Reglas → Twitch).</summary>
    public string MenuSummary
    {
        get
        {
            var menu = Runtime.TwitchMenu();
            var bits = menu.Count(m => m.Kind == TwitchOverlayKinds.Bits);
            var rewards = menu.Count - bits;
            return menu.Count == 0
                ? "Aún no hay bits ni recompensas con efecto en Reglas → Twitch."
                : $"{bits} tramos de bits y {rewards} recompensas con efecto (Reglas → Twitch).";
        }
    }

    private void PublishDesigns()
    {
        var p = Package;
        _feed.SetLook(p.Look.ToData());
        _feed.SetCounter(p.Look.ResolveCounterTitle(Lives), Runtime.DeathCounter.Value, Lives);
        _feed.SetCounterDesign(p.Counter);
        _feed.SetGoalDesign(p.Goals);
        _feed.SetAlertDesign(p.Alerts);
        _feed.SetBoard(p.GiftBoard);
        _feed.SetTwitchAlertDesign(p.TwitchAlerts);
        _feed.SetTwitchBoardDesign(p.TwitchBoard);
    }

    /// <summary>Las reglas de regalos se guardaron (o cambió el juego): el panel de regalos se actualiza.</summary>
    public void RefreshGifts()
    {
        if (Web.IsRunning)
        {
            _feed.SetGifts(_shell.Gifts.Rows.Select(r => r.Model));
            _feed.SetGoals(Runtime.Goals.Snapshots());
        }
    }

    /// <summary>Cambió el modo del contador (muertes o vidas): el título automático también.</summary>
    public void RefreshCounter()
    {
        if (Web.IsRunning)
        {
            _feed.SetCounter(Package.Look.ResolveCounterTitle(Lives), Runtime.DeathCounter.Value, Lives);
        }
    }

    private void OnCounterChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(RefreshCounter);

    private void OnGoalsChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        if (Web.IsRunning)
        {
            _feed.SetGoals(Runtime.Goals.Snapshots());
        }
    });

    private void OnGiftHit(object? sender, OverlayGiftHitEventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        if (Web.IsRunning)
        {
            _feed.Highlight(e.GiftName, e.GiftId);
        }
    });

    private void OnAlert(object? sender, OverlayAlertEventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        if (!Web.IsRunning)
        {
            return;
        }

        string? image = null;
        int? diamonds = null;
        if (e.Kind == "gift")
        {
            var mapped = _shell.Gifts.Rows.Select(r => r.Model).FirstOrDefault(g =>
                (e.GiftId.Length > 0 && string.Equals(g.Id, e.GiftId, StringComparison.OrdinalIgnoreCase)) ||
                string.Equals(g.Gift, e.Title, StringComparison.OrdinalIgnoreCase));
            var catalog = Runtime.Catalog.FindByKey(e.GiftId.Length > 0 ? e.GiftId : e.Title);
            image = mapped?.ResolvedImagePath ?? catalog?.ImagePath;
            diamonds = mapped?.Diamonds ?? catalog?.Diamonds;
        }

        _feed.Alert(e.Kind, e.User, e.Title, e.Count, image, diamonds);
    });

    /// <summary>Bits o canje: alerta y, para el panel, suma a la sesión (se guarda: un reinicio no pierde la meta).</summary>
    private void OnTwitch(object? sender, OverlayTwitchEventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        var tally = Prefs.ResolveTwitchTally();
        Prefs.TwitchTally = e.Kind == TwitchOverlayKinds.Redeem
            ? tally.AddRedeem(e.User, e.Title, e.Amount)
            : tally.AddCheer(e.User, e.Amount);
        Prefs.Save();
        OnPropertyChanged(nameof(TallySummary));
        if (Web.IsRunning)
        {
            _feed.TwitchAlert(e.Kind, e.User, e.Amount, e.Title, e.Message, e.Effect);
            _feed.SetTwitchTally(Prefs.TwitchTally);
        }
    });

    // ------------------------------------------------------------------ diseños

    /// <summary>Cambia una parte de los diseños, la manda a OBS al momento y la guarda poco después.</summary>
    private void Update(Func<OverlayDesignPackage, OverlayDesignPackage> change)
    {
        Prefs.Overlays = change(Package).Normalized();
        _saveTimer.Stop();
        _saveTimer.Start();
        if (Web.IsRunning)
        {
            PublishDesigns();
        }
    }

    /// <summary>Guarda ya lo pendiente (la app pasa a segundo plano).</summary>
    public void Flush()
    {
        if (_saveTimer.IsEnabled)
        {
            _saveTimer.Stop();
            Prefs.Save();
        }
    }

    public OverlayDesignerViewModel CreateDesigner(string key) => key switch
    {
        KeyAlerts => OverlayDesigners.Alerts(this),
        KeyGifts => OverlayDesigners.Gifts(this),
        KeyGoals => OverlayDesigners.Goals(this),
        KeyCounter => OverlayDesigners.Counter(this),
        KeyTwitch => OverlayDesigners.TwitchAlerts(this),
        KeyTwitchBoard => OverlayDesigners.TwitchBoard(this),
        _ => OverlayDesigners.Look(this),
    };

    // Acceso de los editores (OverlayDesigners) a cada parte del paquete.
    internal OverlayDesignPackage Current => Package;

    internal void Set(Func<OverlayDesignPackage, OverlayDesignPackage> change) => Update(change);

    internal string UrlOf(string key) => Entries.FirstOrDefault(e => e.Key == key)?.Url ?? "";

    internal void CopyUrl(string url) => Copy(url);

    // ------------------------------------------------------------------ pruebas

    /// <summary>Alerta de muestra: con la imagen de un regalo de la lista si la hay.</summary>
    internal void TestGiftAlert(bool big)
    {
        if (!EnsureRunning())
        {
            return;
        }

        var gift = _shell.Gifts.Rows.Select(r => r.Model)
            .Where(g => g.ResolvedImagePath != null)
            .OrderBy(g => big ? -(g.Diamonds ?? 0) : g.Diamonds ?? 0)
            .FirstOrDefault();
        var diamonds = big ? Math.Max(Package.Alerts.BigDiamonds, gift?.Diamonds ?? 0) : gift?.Diamonds ?? 1;
        _feed.Alert("gift", "Espectador", gift?.Gift ?? "Rosa", big ? 1 : 5, gift?.ResolvedImagePath, diamonds);
    }

    internal void TestFollowAlert()
    {
        if (EnsureRunning())
        {
            _feed.Alert("follow", "Espectador", "", 1, null);
        }
    }

    internal void TestHighlight()
    {
        if (!EnsureRunning())
        {
            return;
        }

        var item = GiftBoard.Arrange(_shell.Gifts.Rows.Select(r => r.Model), Package.GiftBoard).FirstOrDefault();
        if (item == null)
        {
            _shell.Toast("Marca algún regalo «En el panel de regalos» (Reglas → Regalos) para verlo en el overlay.", error: true);
            return;
        }

        _feed.Highlight(item.Name, item.Id);
    }

    internal void TestTwitch(string kind, int amount)
    {
        if (!EnsureRunning())
        {
            return;
        }

        // Con las reglas de verdad: la prueba enseña el efecto que lanzaría esa cantidad (o la primera recompensa).
        var menu = Runtime.TwitchMenu();
        if (kind == TwitchOverlayKinds.Redeem)
        {
            var reward = menu.FirstOrDefault(m => m.Kind == TwitchOverlayKinds.Redeem);
            _feed.TwitchAlert(kind, "Espectador", amount, reward?.Title ?? "Hidratarse", "¡Toma agua!", reward?.Effect ?? "");
        }
        else
        {
            var effect = TwitchEffectMenu.Match(menu, kind, amount, null)?.Effect ?? "";
            _feed.TwitchAlert(kind, "Espectador", amount, "", amount >= 1000 ? "¡Vamos con todo!" : "Cheer100 ¡Buen directo!", effect);
        }
    }

    /// <summary>El panel de Twitch con datos de muestra unos segundos; luego vuelve el de la sesión.</summary>
    internal void TestTwitchBoard()
    {
        if (!EnsureRunning())
        {
            return;
        }

        var target = Package.TwitchBoard.GoalTarget;
        var sample = TwitchTally.Empty
            .AddCheer("Lluvia", (int)(target * 0.35))
            .AddCheer("Nube", (int)(target * 0.2))
            .AddCheer("Rayo", (int)(target * 0.1))
            .AddRedeem("Sol", "Hidratarse", 500)
            .AddRedeem("Luna", "Elegir canción", 2000);
        _feed.SetTwitchTally(sample);
        _sampleTimer.Stop();
        _sampleTimer.Start();
        _shell.Toast("Datos de muestra durante 8 segundos.");
    }

    internal void TestCounter(int delta) =>
        Runtime.DeathCounter.Restore(Math.Max(0, Runtime.DeathCounter.Value + delta));

    private bool EnsureRunning()
    {
        if (Web.IsRunning)
        {
            return true;
        }

        _shell.Toast("Enciende los overlays para probarlos.", error: true);
        return false;
    }

    /// <summary>Dos toques: pone a cero los bits, el top y los canjes del panel de Twitch.</summary>
    [RelayCommand]
    private void ResetTally()
    {
        if (!ConfirmingTallyReset)
        {
            ConfirmingTallyReset = true;
            return;
        }

        ConfirmingTallyReset = false;
        Prefs.TwitchTally = TwitchTally.Empty;
        Prefs.Save();
        OnPropertyChanged(nameof(TallySummary));
        if (Web.IsRunning)
        {
            _feed.SetTwitchTally(TwitchTally.Empty);
        }

        _shell.Toast("Sesión de Twitch a cero.");
    }

    [RelayCommand]
    private void CancelTallyReset() => ConfirmingTallyReset = false;

    // ------------------------------------------------------------------ exportar / importar

    [RelayCommand]
    private async Task ExportAsync()
    {
        if (MobileStorage.Provider is not { } provider)
        {
            return;
        }

        try
        {
            var file = await provider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Exportar diseños de los overlays",
                SuggestedFileName = "diseños" + OverlayDesignPackage.FileExtension,
                DefaultExtension = "json",
            });
            if (file is null)
            {
                return;
            }

            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(Package.ToJson());
            _shell.Toast("Diseños exportados. En el PC: Inicio → Overlays para OBS → Importar diseños.");
        }
        catch (Exception ex)
        {
            _shell.Toast($"No se pudo exportar: {ex.Message}", error: true);
        }
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        if (MobileStorage.Provider is not { } provider)
        {
            return;
        }

        try
        {
            var files = await provider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Importar diseños de los overlays",
                AllowMultiple = false,
            });
            if (files.Count == 0)
            {
                return;
            }

            await using var stream = await files[0].OpenReadAsync();
            using var reader = new StreamReader(stream);
            var json = await reader.ReadToEndAsync();
            if (!OverlayDesignPackage.TryParse(json, out var package, out var error))
            {
                _shell.Toast(error, error: true);
                return;
            }

            Prefs.Overlays = package;
            Prefs.Save();
            PublishAll();
            _shell.Toast("Diseños importados: los overlays ya se ven con ellos.");
        }
        catch (Exception ex)
        {
            _shell.Toast($"No se pudo importar: {ex.Message}", error: true);
        }
    }

    private static OverlayEntry Entry(string key, string title, string description, string icon) => new()
    {
        Key = key,
        Title = title,
        Description = description,
        Icon = Application.Current?.TryGetResource(icon, null, out var res) == true ? res as Geometry : null,
    };

    public void Dispose()
    {
        Flush();
        _watchTimer.Stop();
        _sampleTimer.Stop();
        Runtime.DeathCounter.Changed -= OnCounterChanged;
        Runtime.Goals.Changed -= OnGoalsChanged;
        Runtime.Overlay.AlertRaised -= OnAlert;
        Runtime.Overlay.GiftReceived -= OnGiftHit;
        Runtime.Overlay.TwitchRaised -= OnTwitch;
        Runtime.RulesChanged -= OnRulesChanged;
        Runtime.ProfileChanged -= OnRulesChanged;
        Web.Dispose();
    }
}
