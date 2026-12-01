using HiveShock.Configuration;
using HiveShock.Hosting;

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

    public static MobilePreferences Load() => UserDataStore.Load<MobilePreferences>(FileName) ?? new MobilePreferences();

    public void Save() => UserDataStore.Save(FileName, this);

    public DeathCounterMode ResolveCounterMode() =>
        string.Equals(CounterMode, "lives", StringComparison.OrdinalIgnoreCase) ? DeathCounterMode.Lives : DeathCounterMode.CountUp;
}
