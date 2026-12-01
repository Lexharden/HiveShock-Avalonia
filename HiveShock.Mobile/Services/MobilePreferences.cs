using HiveShock.Configuration;
using HiveShock.Hosting;
using HiveShock.Overlays;

namespace HiveShock.Mobile.Services;

/// <summary>
/// Ajustes propios de la app móvil (el escritorio tiene los suyos). Viven en la carpeta de datos del usuario con
/// respaldo, como el resto (<see cref="UserDataStore"/>).
/// </summary>
public sealed class MobilePreferences
{
    private const string FileName = ".hiveshock-mobile.json";

    /// <summary><c>count_up</c> (muertes) o <c>lives</c> (vidas que bajan).</summary>
    public string CounterMode { get; set; } = "count_up";
    public int CounterStart { get; set; }
    public int? CounterValue { get; set; }

    /// <summary>Sección abierta en Reglas la última vez.</summary>
    public string RulesSection { get; set; } = "gifts";

    /// <summary>Última comprobación automática de versión nueva (una al día como mucho).</summary>
    public DateTime LastUpdateCheckUtc { get; set; }

    // ------------------------------------------------------------------ overlays para OBS

    /// <summary>Servidor de overlays encendido (lo enciende el usuario en Ajustes → Overlays).</summary>
    public bool OverlayServerEnabled { get; set; }

    /// <summary>
    /// Escuchar en la wifi para que OBS en un PC cargue los overlays del teléfono (lo normal en el móvil). Exige la clave
    /// en la dirección. Apagado, solo llegan las apps del propio teléfono.
    /// </summary>
    public bool OverlayLan { get; set; } = true;

    public int OverlayPort { get; set; } = 7878;
    public string OverlayToken { get; set; } = "";

    /// <summary>Sin red local, copiar las direcciones con el dominio de HiveShock (apunta a 127.0.0.1) en vez de la IP.</summary>
    public bool OverlayUseDomain { get; set; } = true;

    /// <summary>Aspecto y diseño de los seis overlays (mismo formato que el archivo que se comparte con el escritorio).</summary>
    public OverlayDesignPackage Overlays { get; set; } = new();

    /// <summary>Bits de la sesión, top y últimos canjes del panel de Twitch (sobreviven a un reinicio).</summary>
    public TwitchTally TwitchTally { get; set; } = new();

    public OverlayDesignPackage ResolveOverlays() => (Overlays ?? OverlayDesignPackage.Default).Normalized();

    public TwitchTally ResolveTwitchTally() => (TwitchTally ?? TwitchTally.Empty).Normalized();

    public int ResolveOverlayPort() => OverlayPort is >= 1024 and <= 65535 ? OverlayPort : 7878;

    /// <summary>Clave de las direcciones en la red local; se crea la primera vez.</summary>
    public string EnsureOverlayToken()
    {
        if (string.IsNullOrWhiteSpace(OverlayToken))
        {
            OverlayToken = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
            Save();
        }

        return OverlayToken;
    }

    public static MobilePreferences Load() => UserDataStore.Load<MobilePreferences>(FileName) ?? new MobilePreferences();

    public void Save() => UserDataStore.Save(FileName, this);

    public DeathCounterMode ResolveCounterMode() =>
        string.Equals(CounterMode, "lives", StringComparison.OrdinalIgnoreCase) ? DeathCounterMode.Lives : DeathCounterMode.CountUp;
}
