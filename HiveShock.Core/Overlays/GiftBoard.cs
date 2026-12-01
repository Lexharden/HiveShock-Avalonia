using HiveShock.Configuration;

namespace HiveShock.Overlays;

/// <summary>
/// Cómo se dibuja el panel de regalos en directo: rejilla de filas × columnas, estilo de tarjeta, rotación
/// (los regalos que no caben se desvanecen y aparecen por turnos) y animaciones. Lo comparten la ventana nativa y
/// la página web de OBS, así que todo valor llega ya acotado con <see cref="Normalized"/>.
/// </summary>
public sealed record GiftBoardSettings
{
    /// <summary>Columnas de la rejilla (1–8).</summary>
    public int Columns { get; init; } = 3;

    /// <summary>Filas visibles a la vez (1–6) cuando se rota. Sin rotación se ven todos y la rejilla crece.</summary>
    public int Rows { get; init; } = 2;

    /// <summary><c>tile</c> (imagen grande y nombre debajo), <c>row</c> (imagen al lado) o <c>icon</c> (solo imagen).</summary>
    public string CardStyle { get; init; } = GiftBoard.StyleTile;

    /// <summary>Lado de la imagen del regalo en píxeles a escala 1 (24–160).</summary>
    public double ImageSize { get; init; } = 64;

    /// <summary>Separación entre tarjetas (0–40).</summary>
    public double Gap { get; init; } = 10;

    /// <summary>Redondeo de las tarjetas (0–40).</summary>
    public double CornerRadius { get; init; } = 14;

    public bool ShowNames { get; init; } = true;

    /// <summary>Enseña el precio en diamantes cuando el regalo lo tiene.</summary>
    public bool ShowDiamonds { get; init; } = true;

    /// <summary><c>manual</c> (orden de la lista), <c>cheap</c>, <c>expensive</c> o <c>name</c>.</summary>
    public string Sort { get; init; } = GiftBoard.SortManual;

    /// <summary>Si hay más regalos que huecos (filas × columnas), se van turnando. Sin rotación se ven todos a la vez.</summary>
    public bool Rotate { get; init; } = true;

    /// <summary><c>page</c> (cambia la rejilla entera) o <c>slot</c> (cambia una tarjeta cada vez).</summary>
    public string RotateMode { get; init; } = GiftBoard.RotatePage;

    /// <summary>Segundos que se queda cada página (o entre cambios de tarjeta en modo <c>slot</c>) (2–60).</summary>
    public double RotateSeconds { get; init; } = 6;

    /// <summary><c>fade</c>, <c>slide</c>, <c>zoom</c>, <c>flip</c> o <c>none</c>.</summary>
    public string Transition { get; init; } = GiftBoard.TransitionFade;

    /// <summary>Duración de la transición en milisegundos (150–2000).</summary>
    public int TransitionMs { get; init; } = 600;

    /// <summary>Las tarjetas entran y salen en cascada (una detrás de otra) en vez de todas a la vez.</summary>
    public bool Stagger { get; init; } = true;

    /// <summary>Las imágenes flotan suavemente mientras están en pantalla.</summary>
    public bool IdleFloat { get; init; } = true;

    /// <summary>Qué hace una tarjeta cuando llega ese regalo: <c>pulse</c>, <c>glow</c>, <c>shake</c> o <c>none</c>.</summary>
    public string HitEffect { get; init; } = GiftBoard.HitPulse;

    /// <summary>Barra fina bajo la rejilla que se llena hasta el siguiente cambio.</summary>
    public bool ShowProgress { get; init; } = true;

    /// <summary>Si el regalo que llega no está a la vista, se salta a la página que lo contiene.</summary>
    public bool JumpToHit { get; init; } = true;

    /// <summary>Color de acento del panel (#RRGGBB). Vacío = el acento del tema.</summary>
    public string AccentColor { get; init; } = "";

    /// <summary>Opacidad de todo el panel (0.1–1).</summary>
    public double Opacity { get; init; } = 1;

    /// <summary>Opacidad propia del fondo de las tarjetas (0 = la general).</summary>
    public double BackgroundOpacity { get; init; }

    public static GiftBoardSettings Default { get; } = new();

    public int PageSize => Columns * Rows;

    /// <summary>Copia con todos los valores dentro de rango y los textos reconocidos (lo desconocido vuelve al valor por defecto).</summary>
    public GiftBoardSettings Normalized() => this with
    {
        Columns = Math.Clamp(Columns, 1, 8),
        Rows = Math.Clamp(Rows, 1, 6),
        CardStyle = Pick(CardStyle, GiftBoard.StyleTile, GiftBoard.StyleRow, GiftBoard.StyleIcon),
        ImageSize = ClampD(ImageSize, 24, 160, 64),
        Gap = ClampD(Gap, 0, 40, 10, allowZero: true),
        CornerRadius = ClampD(CornerRadius, 0, 40, 14, allowZero: true),
        Sort = Pick(Sort, GiftBoard.SortManual, GiftBoard.SortCheap, GiftBoard.SortExpensive, GiftBoard.SortName),
        RotateMode = Pick(RotateMode, GiftBoard.RotatePage, GiftBoard.RotateSlot),
        RotateSeconds = ClampD(RotateSeconds, 2, 60, 6),
        Transition = Pick(Transition, GiftBoard.TransitionFade, GiftBoard.TransitionSlide, GiftBoard.TransitionZoom,
            GiftBoard.TransitionFlip, GiftBoard.TransitionNone),
        TransitionMs = TransitionMs <= 0 ? 600 : Math.Clamp(TransitionMs, 150, 2000),
        HitEffect = Pick(HitEffect, GiftBoard.HitPulse, GiftBoard.HitGlow, GiftBoard.HitShake, GiftBoard.HitNone),
        AccentColor = IsHexColor(AccentColor) ? AccentColor.Trim().ToUpperInvariant() : "",
        Opacity = DesignRules.Opacity(Opacity),
        BackgroundOpacity = DesignRules.BackgroundOpacity(BackgroundOpacity),
    };

    private static string Pick(string? value, string fallback, params string[] others)
    {
        var v = value?.Trim().ToLowerInvariant() ?? "";
        return v == fallback || others.Contains(v) ? v : fallback;
    }

    private static double ClampD(double value, double min, double max, double fallback, bool allowZero = false)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0 || (!allowZero && value == 0))
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }

    private static bool IsHexColor(string? value)
    {
        var v = value?.Trim() ?? "";
        return v.Length == 7 && v[0] == '#' && v.Skip(1).All(Uri.IsHexDigit);
    }
}

/// <summary>Un regalo tal como lo pinta el panel (ya filtrado y ordenado).</summary>
public sealed record GiftBoardItem(string Id, string Name, IReadOnlyList<string> Also, string Label, int? Diamonds, string? ImagePath)
{
    /// <summary>¿Es este el regalo que acaba de llegar? Por id si viene, si no por nombre o alias (sin mayúsculas).</summary>
    public bool Matches(string giftName, string? giftId)
    {
        if (!string.IsNullOrWhiteSpace(giftId) && string.Equals(Id, giftId, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals(Name, giftName, StringComparison.OrdinalIgnoreCase) ||
               Also.Any(alias => string.Equals(alias, giftName, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>Reglas del panel de regalos que no dependen de cómo se dibuja: qué regalos, en qué orden y en qué página.</summary>
public static class GiftBoard
{
    public const string StyleTile = "tile";
    public const string StyleRow = "row";
    public const string StyleIcon = "icon";

    public const string SortManual = "manual";
    public const string SortCheap = "cheap";
    public const string SortExpensive = "expensive";
    public const string SortName = "name";

    public const string RotatePage = "page";
    public const string RotateSlot = "slot";

    public const string TransitionFade = "fade";
    public const string TransitionSlide = "slide";
    public const string TransitionZoom = "zoom";
    public const string TransitionFlip = "flip";
    public const string TransitionNone = "none";

    public const string HitPulse = "pulse";
    public const string HitGlow = "glow";
    public const string HitShake = "shake";
    public const string HitNone = "none";

    /// <summary>Los regalos marcados para el overlay, en el orden que pide <paramref name="settings"/>.</summary>
    public static IReadOnlyList<GiftBoardItem> Arrange(IEnumerable<EditableGift> gifts, GiftBoardSettings settings)
    {
        var items = gifts
            .Where(g => g.Overlay)
            .Select(g => new GiftBoardItem(g.Id, g.Gift, g.Also.ToList(), g.OverlayLabel, g.Diamonds, g.ResolvedImagePath))
            .ToList();

        // OrderBy es estable: a igual precio se respeta el orden de la lista. Sin precio va al final.
        return settings.Sort switch
        {
            SortCheap => items.OrderBy(i => i.Diamonds ?? int.MaxValue).ToList(),
            SortExpensive => items.OrderByDescending(i => i.Diamonds ?? -1).ToList(),
            SortName => items.OrderBy(i => i.Label, StringComparer.CurrentCultureIgnoreCase).ToList(),
            _ => items,
        };
    }

    /// <summary>¿Hay más regalos que huecos y hay que turnarlos?</summary>
    public static bool Rotates(int itemCount, GiftBoardSettings settings) =>
        settings.Rotate && itemCount > settings.PageSize;

    /// <summary>Huecos de la rejilla: filas × columnas al rotar; sin rotación, uno por regalo.</summary>
    public static int SlotCount(int itemCount, GiftBoardSettings settings) =>
        settings.Rotate ? Math.Min(itemCount, settings.PageSize) : itemCount;

    /// <summary>Cuántas páginas hacen falta (al menos una). Sin rotación siempre es una.</summary>
    public static int PageCount(int itemCount, GiftBoardSettings settings) =>
        Rotates(itemCount, settings) ? (itemCount + settings.PageSize - 1) / settings.PageSize : 1;

    /// <summary>Los regalos de una página (la última puede venir incompleta). Sin rotación, todos.</summary>
    public static IReadOnlyList<T> Page<T>(IReadOnlyList<T> items, int page, GiftBoardSettings settings)
    {
        if (!Rotates(items.Count, settings))
        {
            return settings.Rotate ? items.Take(settings.PageSize).ToList() : items.ToList();
        }

        var pages = PageCount(items.Count, settings);
        var p = ((page % pages) + pages) % pages;
        return items.Skip(p * settings.PageSize).Take(settings.PageSize).ToList();
    }

    /// <summary>Página en la que está el elemento <paramref name="index"/>.</summary>
    public static int PageOf(int index, GiftBoardSettings settings) =>
        settings.Rotate ? Math.Max(0, index) / settings.PageSize : 0;

    /// <summary>
    /// Modo «una a una»: con los huecos ocupados por <paramref name="visible"/> (índices en la lista completa),
    /// elige qué hueco cambia (<paramref name="slot"/>, en rueda) y qué regalo oculto entra: el siguiente que no se ve.
    /// Null si no hay nada que cambiar (todos caben).
    /// </summary>
    public static (int Slot, int Incoming)? NextSlotSwap(IReadOnlyList<int> visible, int itemCount, int slot, int cursor)
    {
        if (visible.Count == 0 || itemCount <= visible.Count)
        {
            return null;
        }

        var shown = visible.ToHashSet();
        for (var step = 0; step < itemCount; step++)
        {
            var candidate = (cursor + step) % itemCount;
            if (!shown.Contains(candidate))
            {
                return (((slot % visible.Count) + visible.Count) % visible.Count, candidate);
            }
        }

        return null;
    }
}
