using System.Text.Json;
using HiveShock.Localization;

namespace HiveShock.Overlays;

/// <summary>
/// Aspecto general de los overlays (escala, fondo, colores, tamaños y títulos) tal como se guarda. Los colores vacíos
/// usan la paleta oscura por defecto. Lo usan la app móvil y el archivo de diseños que se comparte con el escritorio.
/// </summary>
public sealed record OverlayLookSettings
{
    public const string AlignCenter = "center";
    public const string AlignLeft = "left";

    public double Scale { get; init; } = 1.5;
    public bool ShowBackground { get; init; } = true;
    public double BackgroundOpacity { get; init; } = 0.94;
    public double NumberSize { get; init; } = 72;
    public double TitleSize { get; init; } = 16;
    public double GiftNameSize { get; init; } = 14;
    public string NumberColor { get; init; } = "";
    public string TitleColor { get; init; } = "";
    public string GiftColor { get; init; } = "";
    public string BackgroundColor { get; init; } = "";
    public string Align { get; init; } = AlignCenter;

    /// <summary>Título del contador; vacío = «Muertes» o «Vidas» según el modo.</summary>
    public string CounterTitle { get; init; } = "";

    public string GiftsTitle { get; init; } = "Regalos";
    public bool ShowGiftsTitle { get; init; } = true;

    public static OverlayLookSettings Default { get; } = new();

    public OverlayLookSettings Normalized() => this with
    {
        Scale = DesignRules.Clamp(Scale, 1, 3, 1.5),
        BackgroundOpacity = DesignRules.Clamp(BackgroundOpacity, 0.15, 1, 0.94),
        NumberSize = DesignRules.Clamp(NumberSize, 28, 140, 72),
        TitleSize = DesignRules.Clamp(TitleSize, 10, 36, 16),
        GiftNameSize = DesignRules.Clamp(GiftNameSize, 10, 32, 14),
        NumberColor = DesignRules.Color(NumberColor),
        TitleColor = DesignRules.Color(TitleColor),
        GiftColor = DesignRules.Color(GiftColor),
        BackgroundColor = DesignRules.Color(BackgroundColor),
        Align = DesignRules.Pick(Align, AlignCenter, AlignLeft),
        CounterTitle = (CounterTitle ?? "").Trim() is { Length: > 40 } t ? t[..40] : (CounterTitle ?? "").Trim(),
        GiftsTitle = DesignRules.Text(GiftsTitle, "Regalos", 40),
    };

    /// <summary>El título del contador ya resuelto.</summary>
    public string ResolveCounterTitle(bool lives)
    {
        var custom = Normalized().CounterTitle;
        return OverlayTitles.ResolveCounter(custom, lives);
    }

    /// <summary>El aspecto en la forma que leen las páginas web, con la paleta oscura donde no hay color propio.</summary>
    public OverlayLookData ToData()
    {
        var n = Normalized();
        var palette = OverlayLookData.Default;
        return palette with
        {
            Scale = n.Scale,
            ShowBackground = n.ShowBackground,
            BackgroundOpacity = n.BackgroundOpacity,
            CardColor = Or(n.BackgroundColor, palette.CardColor),
            BorderColor = Or(n.BackgroundColor, palette.BorderColor),
            NumberColor = Or(n.NumberColor, palette.NumberColor),
            TitleColor = Or(n.TitleColor, palette.TitleColor),
            GiftColor = Or(n.GiftColor, palette.GiftColor),
            NumberSize = n.NumberSize,
            TitleSize = n.TitleSize,
            GiftNameSize = n.GiftNameSize,
            AlignCenter = n.Align != AlignLeft,
            GiftsTitle = n.GiftsTitle,
            ShowGiftsTitle = n.ShowGiftsTitle,
        };
    }

    private static string Or(string value, string fallback) => value.Length > 0 ? value : fallback;
}

/// <summary>
/// Todos los diseños de los overlays en un solo archivo: el aspecto general y el diseño de cada overlay. Se exporta
/// e importa entre el escritorio y el móvil para que el directo se vea igual se lleve desde donde se lleve.
/// </summary>
public sealed record OverlayDesignPackage
{
    public const string FormatId = "hiveshock-overlays";
    public const int CurrentVersion = 1;
    public const string FileExtension = ".hiveshock-overlays.json";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public string Format { get; init; } = FormatId;
    public int Version { get; init; } = CurrentVersion;
    public OverlayLookSettings Look { get; init; } = new();
    public GiftBoardSettings GiftBoard { get; init; } = new();
    public CounterDesign Counter { get; init; } = new();
    public GoalDesign Goals { get; init; } = new();
    public AlertDesign Alerts { get; init; } = new();
    public TwitchAlertDesign TwitchAlerts { get; init; } = new();
    public TwitchBoardDesign TwitchBoard { get; init; } = new();

    public static OverlayDesignPackage Default { get; } = new();

    /// <summary>Cada parte con sus valores acotados; una parte que falte (archivo viejo o editado) vuelve a la de serie.</summary>
    public OverlayDesignPackage Normalized() => this with
    {
        Format = FormatId,
        Version = CurrentVersion,
        Look = (Look ?? OverlayLookSettings.Default).Normalized(),
        GiftBoard = (GiftBoard ?? GiftBoardSettings.Default).Normalized(),
        Counter = (Counter ?? CounterDesign.Default).Normalized(),
        Goals = (Goals ?? GoalDesign.Default).Normalized(),
        Alerts = (Alerts ?? AlertDesign.Default).Normalized(),
        TwitchAlerts = (TwitchAlerts ?? TwitchAlertDesign.Default).Normalized(),
        TwitchBoard = (TwitchBoard ?? TwitchBoardDesign.Default).Normalized(),
    };

    public string ToJson() => JsonSerializer.Serialize(Normalized(), Json);

    /// <summary>Lee un archivo de diseños. False (con el motivo para el usuario) si no es uno de HiveShock o está roto.</summary>
    public static bool TryParse(string? json, out OverlayDesignPackage package, out string error)
    {
        package = Default;
        error = "";
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "El archivo está vacío.";
            return false;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<OverlayDesignPackage>(json, Json);
            if (parsed == null || !string.Equals(parsed.Format, FormatId, StringComparison.Ordinal))
            {
                error = "No es un archivo de diseños de overlays de HiveShock.";
                return false;
            }

            if (parsed.Version > CurrentVersion)
            {
                error = "El archivo es de una versión más nueva de HiveShock. Actualiza la app para importarlo.";
                return false;
            }

            package = parsed.Normalized();
            return true;
        }
        catch (JsonException)
        {
            error = "El archivo no se puede leer: no es un JSON válido.";
            return false;
        }
    }
}
