namespace HiveShock.Localization;

/// <summary>
/// Títulos predeterminados de los overlays (contador y panel de regalos). Un título guardado que es un predeterminado
/// en cualquier idioma («Vidas», «Lives»…) se muestra en el idioma actual; uno escrito por el usuario se respeta.
/// </summary>
public static class OverlayTitles
{
    private const string LivesKey = "overlay_title.lives";
    private const string DeathsKey = "overlay_title.deaths";
    private const string GiftsKey = "overlay_title.gifts";

    public static string Lives => Loc.T(LivesKey);

    public static string Deaths => Loc.T(DeathsKey);

    public static string Gifts => Loc.T(GiftsKey);

    public static string Counter(bool lives) => lives ? Lives : Deaths;

    public static bool IsLives(string? title) => Loc.IsTextOf(title, LivesKey);

    public static bool IsDeaths(string? title) => Loc.IsTextOf(title, DeathsKey);

    public static bool IsGifts(string? title) => Loc.IsTextOf(title, GiftsKey);

    /// <summary>Vacío o un predeterminado del contador (en cualquier idioma).</summary>
    public static bool IsCounterDefault(string? title) =>
        string.IsNullOrWhiteSpace(title) || IsLives(title) || IsDeaths(title);

    /// <summary>Título del contador a mostrar: el personalizado, o el predeterminado en el idioma actual.</summary>
    public static string ResolveCounter(string? saved, bool livesMode)
    {
        var custom = saved?.Trim() ?? "";
        if (custom.Length == 0)
        {
            return Counter(livesMode);
        }

        if (IsLives(custom))
        {
            return Lives;
        }

        return IsDeaths(custom) ? Deaths : custom;
    }

    /// <summary>Título del panel de regalos a mostrar: el personalizado, o el predeterminado en el idioma actual.</summary>
    public static string ResolveGifts(string? saved)
    {
        var custom = saved?.Trim() ?? "";
        return custom.Length == 0 || IsGifts(custom) ? Gifts : custom;
    }
}
