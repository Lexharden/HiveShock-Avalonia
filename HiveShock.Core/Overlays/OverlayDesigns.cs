using HiveShock.Live;

namespace HiveShock.Overlays;

/// <summary>Utilidades comunes a los diseños de overlay: elegir entre valores conocidos y acotar números.</summary>
internal static class DesignRules
{
    public static string Pick(string? value, string fallback, params string[] others)
    {
        var v = value?.Trim().ToLowerInvariant() ?? "";
        return v == fallback || others.Contains(v) ? v : fallback;
    }

    public static double Clamp(double value, double min, double max, double fallback, bool allowZero = false)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0 || (!allowZero && value == 0))
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }

    public static string Color(string? value)
    {
        var v = value?.Trim() ?? "";
        return v.Length == 7 && v[0] == '#' && v.Skip(1).All(Uri.IsHexDigit) ? v.ToUpperInvariant() : "";
    }

    public static string Text(string? value, string fallback, int max = 80)
    {
        var v = value?.Trim() ?? "";
        if (v.Length == 0)
        {
            return fallback;
        }

        return v.Length > max ? v[..max] : v;
    }

    public static string Transition(string? value) => Pick(value, GiftBoard.TransitionFade, GiftBoard.TransitionSlide,
        GiftBoard.TransitionZoom, GiftBoard.TransitionFlip, GiftBoard.TransitionNone);

    /// <summary>Opacidad del overlay entero: 10–100 %. Fuera de rango o sin valor, opaco.</summary>
    public static double Opacity(double value) =>
        double.IsNaN(value) || double.IsInfinity(value) || value <= 0 ? 1 : Math.Clamp(value, OverlayOpacity.Min, 1);

    /// <summary>Opacidad propia del fondo: 0 = usar la general; si no, 5–100 %.</summary>
    public static double BackgroundOpacity(double value) =>
        double.IsNaN(value) || double.IsInfinity(value) || value <= 0 ? 0 : Math.Clamp(value, OverlayOpacity.MinBackground, 1);
}

/// <summary>
/// Transparencia de los overlays. Cada diseño lleva dos valores: <c>Opacity</c> (todo el overlay, texto incluido) y
/// <c>BackgroundOpacity</c> (solo el fondo de las tarjetas; 0 = la opacidad general de Overlays → General).
/// </summary>
public static class OverlayOpacity
{
    public const double Min = 0.1;
    public const double MinBackground = 0.05;

    /// <summary>La opacidad del fondo que se usa de verdad: la propia del overlay o, si no tiene, la general.</summary>
    public static double Background(double own, double general) =>
        own > 0 ? Math.Clamp(own, MinBackground, 1) : Math.Clamp(general, MinBackground, 1);
}

/// <summary>
/// Contador de vidas / muertes en directo: estilo, icono, qué pasa cuando cambia y el aviso de «pocas vidas».
/// Lo comparten la ventana nativa y la página web.
/// </summary>
public sealed record CounterDesign
{
    public const string StyleCard = "card";
    public const string StyleBadge = "badge";
    public const string StyleMinimal = "minimal";

    public const string IconAuto = "auto";
    public const string IconHeart = "heart";
    public const string IconSkull = "skull";
    public const string IconStar = "star";
    public const string IconNone = "none";

    public const string ChangePop = "pop";
    public const string ChangeBounce = "bounce";
    public const string ChangeRoll = "roll";
    public const string ChangeNone = "none";

    public const string TitleTop = "top";
    public const string TitleBottom = "bottom";
    public const string TitleHidden = "hidden";

    /// <summary><c>card</c> (título y número grande), <c>badge</c> (píldora horizontal) o <c>minimal</c> (solo el número).</summary>
    public string Style { get; init; } = StyleCard;

    /// <summary><c>auto</c> (corazón con vidas, calavera con muertes), <c>heart</c>, <c>skull</c>, <c>star</c> o <c>none</c>.</summary>
    public string Icon { get; init; } = IconAuto;

    /// <summary>Dónde va el título: <c>top</c>, <c>bottom</c> o <c>hidden</c>.</summary>
    public string TitlePosition { get; init; } = TitleTop;

    /// <summary>Animación del número al cambiar: <c>pop</c>, <c>bounce</c>, <c>roll</c> o <c>none</c>.</summary>
    public string ChangeAnimation { get; init; } = ChangePop;

    /// <summary>El número se tiñe un momento: rojo al bajar, verde al subir.</summary>
    public bool FlashOnChange { get; init; } = true;

    /// <summary>Sale un «+1» / «−1» flotando al cambiar.</summary>
    public bool ShowDelta { get; init; } = true;

    /// <summary>Con este valor o menos el número late en rojo (0 = nunca). Pensado para el modo vidas.</summary>
    public int WarnAt { get; init; }

    /// <summary>Color de acento (icono, detalles). Vacío = el del tema.</summary>
    public string AccentColor { get; init; } = "";

    /// <summary>Opacidad de todo el contador (0.1–1).</summary>
    public double Opacity { get; init; } = 1;

    /// <summary>Opacidad propia del fondo (0 = la general).</summary>
    public double BackgroundOpacity { get; init; }

    public static CounterDesign Default { get; } = new();

    public CounterDesign Normalized() => this with
    {
        Style = DesignRules.Pick(Style, StyleCard, StyleBadge, StyleMinimal),
        Icon = DesignRules.Pick(Icon, IconAuto, IconHeart, IconSkull, IconStar, IconNone),
        TitlePosition = DesignRules.Pick(TitlePosition, TitleTop, TitleBottom, TitleHidden),
        ChangeAnimation = DesignRules.Pick(ChangeAnimation, ChangePop, ChangeBounce, ChangeRoll, ChangeNone),
        WarnAt = Math.Clamp(WarnAt, 0, 100_000),
        AccentColor = DesignRules.Color(AccentColor),
        Opacity = DesignRules.Opacity(Opacity),
        BackgroundOpacity = DesignRules.BackgroundOpacity(BackgroundOpacity),
    };

    /// <summary>El icono que se dibuja de verdad (resuelve <c>auto</c> según el modo del contador).</summary>
    public string ResolveIcon(bool lives) => Icon == IconAuto ? (lives ? IconHeart : IconSkull) : Icon;

    /// <summary>¿Toca el aviso de «pocas vidas»?</summary>
    public bool IsWarning(int value) => WarnAt > 0 && value <= WarnAt;
}

/// <summary>Panel de metas: estilo de cada meta, rejilla, rotación y la celebración al completarlas.</summary>
public sealed record GoalDesign
{
    public const string StyleCard = "card";
    public const string StyleBar = "bar";
    public const string StyleRing = "ring";

    public const string CelebrateConfetti = "confetti";
    public const string CelebrateGlow = "glow";
    public const string CelebrateNone = "none";

    /// <summary><c>card</c> (iconos, nombre, número y barra), <c>bar</c> (fila compacta) o <c>ring</c> (anillo de progreso).</summary>
    public string Style { get; init; } = StyleCard;

    /// <summary>Columnas (1–4).</summary>
    public int Columns { get; init; } = 1;

    /// <summary>Metas a la vista a la vez (1–8). Si hay más, se turnan.</summary>
    public int MaxVisible { get; init; } = 3;

    public bool Rotate { get; init; } = true;

    public double RotateSeconds { get; init; } = 8;

    public string Transition { get; init; } = GiftBoard.TransitionSlide;

    public int TransitionMs { get; init; } = 600;

    /// <summary>Grosor de la barra / anillo (3–24).</summary>
    public double BarThickness { get; init; } = 8;

    /// <summary>Un brillo recorre la barra mientras se llena.</summary>
    public bool BarShine { get; init; } = true;

    public bool ShowIcons { get; init; } = true;

    /// <summary>Enseña «3/5».</summary>
    public bool ShowCount { get; init; } = true;

    /// <summary>Enseña «60 %».</summary>
    public bool ShowPercent { get; init; }

    /// <summary>Las metas de una sola vez ya cumplidas desaparecen del panel.</summary>
    public bool HideCompleted { get; init; }

    /// <summary>Qué pasa al completar una meta: <c>confetti</c>, <c>glow</c> o <c>none</c>.</summary>
    public string Celebrate { get; init; } = CelebrateConfetti;

    public string AccentColor { get; init; } = "";

    /// <summary>Opacidad de todo el panel de metas (0.1–1).</summary>
    public double Opacity { get; init; } = 1;

    /// <summary>Opacidad propia del fondo (0 = la general).</summary>
    public double BackgroundOpacity { get; init; }

    public static GoalDesign Default { get; } = new();

    public GoalDesign Normalized() => this with
    {
        Style = DesignRules.Pick(Style, StyleCard, StyleBar, StyleRing),
        Columns = Math.Clamp(Columns, 1, 4),
        MaxVisible = Math.Clamp(MaxVisible, 1, 8),
        RotateSeconds = DesignRules.Clamp(RotateSeconds, 2, 60, 8),
        Transition = DesignRules.Transition(Transition),
        TransitionMs = TransitionMs <= 0 ? 600 : Math.Clamp(TransitionMs, 150, 2000),
        BarThickness = DesignRules.Clamp(BarThickness, 3, 24, 8),
        Celebrate = DesignRules.Pick(Celebrate, CelebrateConfetti, CelebrateGlow, CelebrateNone),
        AccentColor = DesignRules.Color(AccentColor),
        Opacity = DesignRules.Opacity(Opacity),
        BackgroundOpacity = DesignRules.BackgroundOpacity(BackgroundOpacity),
    };

    /// <summary>Metas que se enseñan (sin las cumplidas si así se pide).</summary>
    public IReadOnlyList<GoalSnapshot> Visible(IEnumerable<GoalSnapshot> goals) =>
        goals.Where(g => !HideCompleted || !(g.Closed && !g.Repeat)).ToList();

    public bool Rotates(int count) => Rotate && count > MaxVisible;

    public int PageCount(int count) => Rotates(count) ? (count + MaxVisible - 1) / MaxVisible : 1;

    /// <summary>Las metas de la página <paramref name="page"/> (con vuelta). Sin rotación, las primeras que caben.</summary>
    public IReadOnlyList<T> Page<T>(IReadOnlyList<T> items, int page)
    {
        if (!Rotates(items.Count))
        {
            return items.Take(MaxVisible).ToList();
        }

        var pages = PageCount(items.Count);
        var p = ((page % pages) + pages) % pages;
        return items.Skip(p * MaxVisible).Take(MaxVisible).ToList();
    }

    /// <summary>Progreso 0–1 (una meta cerrada sin repetición cuenta como llena).</summary>
    public static double Fraction(GoalSnapshot goal)
    {
        if (goal.Closed && !goal.Repeat)
        {
            return 1;
        }

        return goal.Need <= 0 ? 0 : Math.Clamp(goal.Count / (double)goal.Need, 0, 1);
    }

    /// <summary>
    /// ¿Se acaba de completar entre dos fotos de la misma meta? Llega al total, se cierra, o (si se repite) vuelve a
    /// empezar desde abajo después de haber avanzado.
    /// </summary>
    public static bool JustCompleted(GoalSnapshot before, GoalSnapshot after)
    {
        if (!string.Equals(before.Id, after.Id, StringComparison.Ordinal))
        {
            return false;
        }

        if (!before.Closed && after.Closed)
        {
            return true;
        }

        if (before.Count < before.Need && after.Count >= after.Need && after.Need > 0)
        {
            return true;
        }

        return after.Repeat && after.Count < before.Count && before.Count > 0;
    }
}

/// <summary>Alertas de regalos y seguidores: posición, estilo, entrada, textos, filtros y celebración.</summary>
public sealed record AlertDesign
{
    public const string PositionTop = "top";
    public const string PositionCenter = "center";
    public const string PositionBottom = "bottom";

    public const string StyleBanner = "banner";
    public const string StyleCard = "card";
    public const string StyleMinimal = "minimal";

    public const string EnterDrop = "drop";
    public const string EnterPop = "pop";
    public const string EnterSlide = "slide";
    public const string EnterFade = "fade";

    public string Position { get; init; } = PositionTop;

    /// <summary><c>banner</c> (imagen al lado del texto), <c>card</c> (imagen grande arriba) o <c>minimal</c> (píldora de texto).</summary>
    public string Style { get; init; } = StyleBanner;

    /// <summary>Entrada: <c>drop</c> (cae), <c>pop</c> (rebota), <c>slide</c> (de lado) o <c>fade</c>.</summary>
    public string Enter { get; init; } = EnterDrop;

    /// <summary>Segundos en pantalla (2–30).</summary>
    public double DurationSeconds { get; init; } = 6;

    /// <summary>Lado de la imagen del regalo (40–220).</summary>
    public double ImageSize { get; init; } = 84;

    public bool ShowGifts { get; init; } = true;
    public bool ShowFollows { get; init; } = true;

    /// <summary>Solo regalos que valgan al menos esto en total (diamantes × cantidad). 0 = todos.</summary>
    public int MinDiamonds { get; init; }

    /// <summary>A partir de este valor total sale confeti y la alerta dura un poco más (0 = nunca).</summary>
    public int BigDiamonds { get; init; } = 1000;

    /// <summary>Texto bajo el nombre para regalos. <c>{gift}</c> = el regalo, <c>{count}</c> = cuántos.</summary>
    public string GiftText { get; init; } = DefaultGiftText;

    /// <summary>Texto bajo el nombre para seguidores nuevos.</summary>
    public string FollowText { get; init; } = DefaultFollowText;

    /// <summary>Aviso sonoro (solo en la página web: la ventana nativa no tiene audio).</summary>
    public bool Sound { get; init; }

    /// <summary>Volumen del aviso (0.05–1).</summary>
    public double Volume { get; init; } = 0.5;

    public string AccentColor { get; init; } = "";

    /// <summary>Opacidad de toda la alerta (0.1–1).</summary>
    public double Opacity { get; init; } = 1;

    /// <summary>Opacidad propia del fondo de la alerta (0 = la general, con un mínimo del 85 % para que se lea).</summary>
    public double BackgroundOpacity { get; init; }

    public const string DefaultGiftText = "envió {gift}";
    public const string DefaultFollowText = "ahora te sigue";

    public static AlertDesign Default { get; } = new();

    public AlertDesign Normalized() => this with
    {
        Position = DesignRules.Pick(Position, PositionTop, PositionCenter, PositionBottom),
        Style = DesignRules.Pick(Style, StyleBanner, StyleCard, StyleMinimal),
        Enter = DesignRules.Pick(Enter, EnterDrop, EnterPop, EnterSlide, EnterFade),
        DurationSeconds = DesignRules.Clamp(DurationSeconds, 2, 30, 6),
        ImageSize = DesignRules.Clamp(ImageSize, 40, 220, 84),
        MinDiamonds = Math.Clamp(MinDiamonds, 0, 1_000_000),
        BigDiamonds = Math.Clamp(BigDiamonds, 0, 1_000_000),
        GiftText = DesignRules.Text(GiftText, DefaultGiftText),
        FollowText = DesignRules.Text(FollowText, DefaultFollowText),
        Volume = DesignRules.Clamp(Volume, 0.05, 1, 0.5),
        AccentColor = DesignRules.Color(AccentColor),
        Opacity = DesignRules.Opacity(Opacity),
        BackgroundOpacity = DesignRules.BackgroundOpacity(BackgroundOpacity),
    };

    /// <summary>
    /// Fondo de la alerta: el propio si se eligió (se respeta aunque sea muy transparente); con el general, al menos
    /// un 85 % para que el texto se lea sobre el juego.
    /// </summary>
    public double ResolveBackground(double general) =>
        BackgroundOpacity > 0 ? OverlayOpacity.Background(BackgroundOpacity, general) : Math.Max(general, 0.85);

    /// <summary>¿Se enseña esta alerta? Filtra por tipo y por valor mínimo (un regalo sin precio conocido pasa).</summary>
    public bool Accepts(string kind, int? diamonds, int count)
    {
        if (kind == "follow")
        {
            return ShowFollows;
        }

        if (!ShowGifts)
        {
            return false;
        }

        return MinDiamonds <= 0 || diamonds is not > 0 || diamonds.Value * Math.Max(1, count) >= MinDiamonds;
    }

    /// <summary>¿Es un regalo «grande» (confeti y algo más de tiempo)?</summary>
    public bool IsBig(string kind, int? diamonds, int count) =>
        kind == "gift" && BigDiamonds > 0 && diamonds is > 0 && diamonds.Value * Math.Max(1, count) >= BigDiamonds;

    /// <summary>La línea de texto de la alerta con los huecos rellenos.</summary>
    public string Line(string kind, string gift, int count) =>
        (kind == "follow" ? FollowText : GiftText)
            .Replace("{gift}", gift, StringComparison.OrdinalIgnoreCase)
            .Replace("{count}", Math.Max(1, count).ToString(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Si el texto no lleva <c>{count}</c>, la cantidad se enseña aparte como «×N».</summary>
    public bool CountInText => GiftText.Contains("{count}", StringComparison.OrdinalIgnoreCase);

    /// <summary>Cuánto dura en pantalla (los grandes, un 50 % más).</summary>
    public TimeSpan Duration(bool big) => TimeSpan.FromSeconds(DurationSeconds * (big ? 1.5 : 1));
}
