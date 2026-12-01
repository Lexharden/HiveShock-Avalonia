using System.Text.Json.Serialization;
using HiveShock.Avalonia.Themes;
using HiveShock.Configuration;
using HiveShock.Hosting;

namespace HiveShock.Avalonia.Services;

public sealed class UiPreferences
{
    public string Theme { get; set; } = "system";
    public string DeathCounterMode { get; set; } = "count_up";
    public int DeathCounterStart { get; set; }
    public int? DeathCounterValue { get; set; }
    public bool DeathOverlayEnabled { get; set; }
    public bool GiftOverlayEnabled { get; set; }
    public bool GoalOverlayEnabled { get; set; }
    public string OverlayTitle { get; set; } = "";
    public double OverlayLeft { get; set; } = double.NaN;
    public double OverlayTop { get; set; } = double.NaN;
    public double GiftOverlayLeft { get; set; } = double.NaN;
    public double GiftOverlayTop { get; set; } = double.NaN;
    public double GoalOverlayLeft { get; set; } = double.NaN;
    public double GoalOverlayTop { get; set; } = double.NaN;
    public double OverlayScale { get; set; } = 1.5;
    public bool DetailLogOpen { get; set; }
    public bool NavExpanded { get; set; } = true;
    public double ActivityPanelHeight { get; set; } = 220;
    /// <summary>Ancho del panel lateral de actividad (interfaz nueva: el panel va a la derecha).</summary>
    public double ActivityPanelWidth { get; set; } = 300;
    /// <summary>El panel de actividad empieza recogido: solo pesa lo justo salvo que el usuario lo abra.</summary>
    public bool ActivityPanelOpen { get; set; }

    /// <summary>La X de la ventana deja HiveShock en la bandeja del sistema (el directo sigue) en vez de cerrarlo.</summary>
    public bool CloseToTray { get; set; } = true;
    /// <summary>Ya se preguntó (una vez) qué hacer al pulsar la X; desde entonces se respeta <see cref="CloseToTray"/>.</summary>
    public bool CloseActionChosen { get; set; }
    /// <summary>El tutorial guiado ya se vio (terminado o saltado). Se puede repetir desde Ayuda o Preferencias.</summary>
    public bool TutorialCompleted { get; set; }

    /// <summary>Última versión cuyas novedades se enseñaron; al abrir una más nueva se muestran las de en medio.</summary>
    public string LastSeenVersion { get; set; } = "";

    /// <summary>No había preferencias guardadas: instalación nueva (no se guarda; se calcula al cargar).</summary>
    [JsonIgnore]
    public bool IsFirstRun { get; private set; }

    /// <summary>Orden de las tarjetas de juego en Inicio (ids de perfil); los que no estén van al final.</summary>
    public List<string> ProfileOrder { get; set; } = [];

    /// <summary>Guarda solo (con una pequeña espera) los cambios de regalos, metas y eventos.</summary>
    public bool AutoSaveEnabled { get; set; } = true;

    /// <summary>Actualizaciones: comprobar al iniciar, descargar sola, incluir pre-releases y versión omitida.</summary>
    public bool UpdateCheckEnabled { get; set; } = true;
    public bool UpdateIncludePrereleases { get; set; }
    public string UpdateSkippedVersion { get; set; } = "";

    /// <summary>Overlays para la «Fuente de navegador» de OBS (servidor local).</summary>
    public bool WebOverlayEnabled { get; set; } = true;
    public int WebOverlayPort { get; set; } = 7878;
    /// <summary>Escuchar también en la red local (otro PC). Exige la clave en la URL.</summary>
    public bool WebOverlayLan { get; set; }
    public string WebOverlayToken { get; set; } = "";

    /// <summary>
    /// Copiar las direcciones con <see cref="HiveShock.Overlays.OverlayHost.Domain"/> (apunta a 127.0.0.1) en vez de
    /// la IP. Activado por defecto. Con la red local activada se usa la IP del equipo: el dominio no llega a otro PC.
    /// </summary>
    public bool WebOverlayUseOfficialDomain { get; set; } = true;

    /// <summary>El host de las direcciones: el dominio de HiveShock si toca, o null (se usa la IP).</summary>
    public string? ResolveWebOverlayDomain() =>
        WebOverlayUseOfficialDomain && !WebOverlayLan ? HiveShock.Overlays.OverlayHost.Domain : null;

    public string GiftsOverlayTitle { get; set; } = "Regalos";
    public bool ShowGiftsOverlayTitle { get; set; } = true;
    public bool OverlayShowBackground { get; set; } = true;
    public double OverlayBackgroundOpacity { get; set; } = 0.94;
    public double OverlayNumberSize { get; set; } = 72;
    public double OverlayTitleSize { get; set; } = 16;
    public double OverlayGiftNameSize { get; set; } = 14;
    public string OverlayNumberColor { get; set; } = "";
    public string OverlayTitleColor { get; set; } = "";
    public string OverlayGiftColor { get; set; } = "";
    public string OverlayBackgroundColor { get; set; } = "";
    public string OverlayAlign { get; set; } = "center";

    /// <summary>Distribución, rotación y animaciones del panel de regalos (ventana y página web).</summary>
    public HiveShock.Overlays.GiftBoardSettings GiftBoard { get; set; } = new();

    /// <summary>El panel de regalos con los valores acotados (un JSON editado a mano no rompe nada).</summary>
    public HiveShock.Overlays.GiftBoardSettings ResolveGiftBoard() =>
        (GiftBoard ?? HiveShock.Overlays.GiftBoardSettings.Default).Normalized();

    /// <summary>Diseño del contador, las metas y las alertas (ventanas y páginas web).</summary>
    public HiveShock.Overlays.CounterDesign CounterDesign { get; set; } = new();
    public HiveShock.Overlays.GoalDesign GoalDesign { get; set; } = new();
    public HiveShock.Overlays.AlertDesign AlertDesign { get; set; } = new();

    public HiveShock.Overlays.CounterDesign ResolveCounterDesign() =>
        (CounterDesign ?? HiveShock.Overlays.CounterDesign.Default).Normalized();

    public HiveShock.Overlays.GoalDesign ResolveGoalDesign() =>
        (GoalDesign ?? HiveShock.Overlays.GoalDesign.Default).Normalized();

    public HiveShock.Overlays.AlertDesign ResolveAlertDesign() =>
        (AlertDesign ?? HiveShock.Overlays.AlertDesign.Default).Normalized();

    /// <summary>Overlays de Twitch: alertas de bits y puntos del canal, y el panel (meta de bits, top y canjes).</summary>
    public HiveShock.Overlays.TwitchAlertDesign TwitchAlertDesign { get; set; } = new();
    public HiveShock.Overlays.TwitchBoardDesign TwitchBoardDesign { get; set; } = new();

    /// <summary>Bits de la sesión, top y últimos canjes: se guardan para que un reinicio no pierda la meta.</summary>
    public HiveShock.Overlays.TwitchTally TwitchTally { get; set; } = new();

    public HiveShock.Overlays.TwitchAlertDesign ResolveTwitchAlertDesign() =>
        (TwitchAlertDesign ?? HiveShock.Overlays.TwitchAlertDesign.Default).Normalized();

    public HiveShock.Overlays.TwitchBoardDesign ResolveTwitchBoardDesign() =>
        (TwitchBoardDesign ?? HiveShock.Overlays.TwitchBoardDesign.Default).Normalized();

    public HiveShock.Overlays.TwitchTally ResolveTwitchTally() =>
        (TwitchTally ?? HiveShock.Overlays.TwitchTally.Empty).Normalized();

    /// <summary>Todos los diseños de los overlays en el formato que se comparte con la app móvil.</summary>
    public HiveShock.Overlays.OverlayDesignPackage ToOverlayPackage() => new HiveShock.Overlays.OverlayDesignPackage
    {
        Look = new HiveShock.Overlays.OverlayLookSettings
        {
            Scale = ResolveOverlayScale(),
            ShowBackground = OverlayShowBackground,
            BackgroundOpacity = OverlayBackgroundOpacity,
            NumberSize = OverlayNumberSize,
            TitleSize = OverlayTitleSize,
            GiftNameSize = OverlayGiftNameSize,
            NumberColor = OverlayNumberColor ?? "",
            TitleColor = OverlayTitleColor ?? "",
            GiftColor = OverlayGiftColor ?? "",
            BackgroundColor = OverlayBackgroundColor ?? "",
            Align = OverlayAlign ?? "center",
            CounterTitle = OverlayTitle?.Trim().ToLowerInvariant() is "muertes" or "vidas" ? "" : OverlayTitle ?? "",
            GiftsTitle = GiftsOverlayTitle ?? "Regalos",
            ShowGiftsTitle = ShowGiftsOverlayTitle,
        },
        GiftBoard = ResolveGiftBoard(),
        Counter = ResolveCounterDesign(),
        Goals = ResolveGoalDesign(),
        Alerts = ResolveAlertDesign(),
        TwitchAlerts = ResolveTwitchAlertDesign(),
        TwitchBoard = ResolveTwitchBoardDesign(),
    }.Normalized();

    /// <summary>Aplica un archivo de diseños (exportado aquí o en el móvil). No guarda: lo hace quien llama.</summary>
    public void ApplyOverlayPackage(HiveShock.Overlays.OverlayDesignPackage package)
    {
        var p = package.Normalized();
        var look = p.Look;
        OverlayScale = look.Scale;
        OverlayShowBackground = look.ShowBackground;
        OverlayBackgroundOpacity = look.BackgroundOpacity;
        OverlayNumberSize = look.NumberSize;
        OverlayTitleSize = look.TitleSize;
        OverlayGiftNameSize = look.GiftNameSize;
        OverlayNumberColor = look.NumberColor;
        OverlayTitleColor = look.TitleColor;
        OverlayGiftColor = look.GiftColor;
        OverlayBackgroundColor = look.BackgroundColor;
        OverlayAlign = look.Align;
        OverlayTitle = look.CounterTitle;
        GiftsOverlayTitle = look.GiftsTitle;
        ShowGiftsOverlayTitle = look.ShowGiftsTitle;
        GiftBoard = p.GiftBoard;
        CounterDesign = p.Counter;
        GoalDesign = p.Goals;
        AlertDesign = p.Alerts;
        TwitchAlertDesign = p.TwitchAlerts;
        TwitchBoardDesign = p.TwitchBoard;
    }

    /// <summary>Ventanas nativas de los overlays de Twitch.</summary>
    public bool TwitchAlertOverlayEnabled { get; set; }
    public double TwitchAlertOverlayLeft { get; set; } = double.NaN;
    public double TwitchAlertOverlayTop { get; set; } = double.NaN;
    public bool TwitchBoardOverlayEnabled { get; set; }
    public double TwitchBoardOverlayLeft { get; set; } = double.NaN;
    public double TwitchBoardOverlayTop { get; set; } = double.NaN;

    /// <summary>Ventana de alertas para capturar en OBS (la alternativa a la página web).</summary>
    public bool AlertOverlayEnabled { get; set; }
    public double AlertOverlayLeft { get; set; } = double.NaN;
    public double AlertOverlayTop { get; set; } = double.NaN;

    private const string FileName = ".hiveshock-ui.json";
    private const string LegacyFileName = ".bridge-ui.json";

    /// <summary>Copia válida más reciente (carpeta del usuario o junto al .exe); ver <see cref="UserDataStore"/>.</summary>
    public static UiPreferences Load() =>
        UserDataStore.Load<UiPreferences>(FileName, LegacyFileName) ?? new UiPreferences { IsFirstRun = true };

    /// <summary>Guarda en las dos ubicaciones con respaldo .bak. Nunca lanza.</summary>
    public void Save() => UserDataStore.Save(FileName, this);

    public bool FollowsSystem =>
        !string.Equals(Theme, "dark", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(Theme, "light", StringComparison.OrdinalIgnoreCase);

    public AppTheme ResolveTheme() => Theme switch
    {
        "dark" => AppTheme.Dark,
        "light" => AppTheme.Light,
        _ => ThemeManager.DetectSystemTheme(),
    };

    public HiveShock.Hosting.DeathCounterMode ResolveDeathMode() =>
        string.Equals(DeathCounterMode, "lives", StringComparison.OrdinalIgnoreCase)
            ? HiveShock.Hosting.DeathCounterMode.Lives
            : HiveShock.Hosting.DeathCounterMode.CountUp;

    public int ResolveDeathStart()
    {
        if (ResolveDeathMode() == HiveShock.Hosting.DeathCounterMode.Lives)
        {
            return DeathCounterStart > 0 ? DeathCounterStart : 500;
        }

        return Math.Max(0, DeathCounterStart);
    }

    public string ResolveOverlayTitle()
    {
        var custom = OverlayTitle?.Trim();
        if (!string.IsNullOrWhiteSpace(custom))
        {
            if (string.Equals(custom, "muertes", StringComparison.OrdinalIgnoreCase))
            {
                return "Muertes";
            }

            if (string.Equals(custom, "vidas", StringComparison.OrdinalIgnoreCase))
            {
                return "Vidas";
            }

            return custom;
        }

        return ResolveDeathMode() == HiveShock.Hosting.DeathCounterMode.Lives ? "Vidas" : "Muertes";
    }

    public void ResetOverlayLook()
    {
        OverlayScale = 1.5;
        OverlayTitle = "";
        GiftsOverlayTitle = "Regalos";
        ShowGiftsOverlayTitle = true;
        OverlayShowBackground = true;
        OverlayBackgroundOpacity = 0.94;
        OverlayNumberSize = 72;
        OverlayTitleSize = 16;
        OverlayGiftNameSize = 14;
        OverlayNumberColor = "";
        OverlayTitleColor = "";
        OverlayGiftColor = "";
        OverlayBackgroundColor = "";
        OverlayAlign = "center";
    }

    public int ResolveWebOverlayPort() => WebOverlayPort is >= 1024 and <= 65535 ? WebOverlayPort : 7878;

    /// <summary>Clave de la URL en modo red local; se crea la primera vez que hace falta.</summary>
    public string EnsureWebOverlayToken()
    {
        if (string.IsNullOrWhiteSpace(WebOverlayToken))
        {
            WebOverlayToken = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
            Save();
        }

        return WebOverlayToken;
    }

    public int ResolveDeathValueToRestore()
    {
        var start = ResolveDeathStart();
        return DeathCounterValue ?? start;
    }

    public double ResolveOverlayScale()
    {
        if (double.IsNaN(OverlayScale) || OverlayScale <= 0)
        {
            return 1.5;
        }

        return Math.Clamp(OverlayScale, 1.0, 3.0);
    }
}
