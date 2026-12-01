using System.Text.RegularExpressions;

namespace HiveShock.Overlays;

/// <summary>Los dos tipos de evento de Twitch que tienen overlay propio.</summary>
public static class TwitchOverlayKinds
{
    /// <summary>Bits (cheer). La cantidad es el número de bits.</summary>
    public const string Bits = "bits";

    /// <summary>Canje de una recompensa de puntos del canal. La cantidad es su coste en puntos.</summary>
    public const string Redeem = "redeem";
}

/// <summary>
/// Nivel de un cheer, como las gemas de Twitch: gris (1), morado (100), verde (1000), azul (5000) y rojo (10000).
/// La alerta y el panel usan su color cuando así se pide.
/// </summary>
public sealed record BitsTier(int Min, string Color, string Name)
{
    public static IReadOnlyList<BitsTier> All { get; } =
    [
        new(1, "#979797", "gris"),
        new(100, "#9C3EE8", "morado"),
        new(1000, "#1DB2A5", "verde"),
        new(5000, "#0099FE", "azul"),
        new(10000, "#F43021", "rojo"),
    ];

    public static BitsTier For(int bits) => All.LastOrDefault(t => bits >= t.Min) ?? All[0];
}

/// <summary>
/// Alertas de Twitch (bits y puntos del canal): posición, estilo, entrada, textos, filtros, colores y celebración.
/// Lo comparten la ventana nativa y la página web.
/// </summary>
public sealed partial record TwitchAlertDesign
{
    /// <summary>Morado de Twitch: acento por defecto de los canjes.</summary>
    public const string TwitchPurple = "#9146FF";

    public const string DefaultBitsText = "envió {bits} bits";
    public const string DefaultRedeemText = "canjeó {reward}";

    /// <summary><c>top</c>, <c>center</c> o <c>bottom</c> (como <see cref="AlertDesign"/>).</summary>
    public string Position { get; init; } = AlertDesign.PositionTop;

    /// <summary><c>banner</c>, <c>card</c> o <c>minimal</c>.</summary>
    public string Style { get; init; } = AlertDesign.StyleBanner;

    /// <summary><c>drop</c>, <c>pop</c>, <c>slide</c> o <c>fade</c>.</summary>
    public string Enter { get; init; } = AlertDesign.EnterPop;

    /// <summary>Segundos en pantalla (2–30).</summary>
    public double DurationSeconds { get; init; } = 6;

    /// <summary>Lado del icono (gema o puntos) (40–220).</summary>
    public double IconSize { get; init; } = 84;

    public bool ShowBits { get; init; } = true;
    public bool ShowRedemptions { get; init; } = true;

    /// <summary>Solo cheers de al menos estos bits (0 = todos).</summary>
    public int MinBits { get; init; }

    /// <summary>Desde estos bits sale confeti y la alerta dura un 50 % más (0 = nunca).</summary>
    public int BigBits { get; init; } = 1000;

    /// <summary>Solo canjes que cuesten al menos estos puntos (0 = todos).</summary>
    public int MinCost { get; init; }

    /// <summary>Texto de los bits. <c>{bits}</c> = cuántos.</summary>
    public string BitsText { get; init; } = DefaultBitsText;

    /// <summary>Texto de los canjes. <c>{reward}</c> = la recompensa, <c>{cost}</c> = su coste.</summary>
    public string RedeemText { get; init; } = DefaultRedeemText;

    /// <summary>Enseña el mensaje del cheer o lo que escribió el espectador al canjear.</summary>
    public bool ShowMessage { get; init; } = true;

    /// <summary>Enseña el coste del canje en una píldora.</summary>
    public bool ShowCost { get; init; } = true;

    /// <summary>Los bits toman el color de su gema (gris, morado, verde, azul, rojo) en vez del acento.</summary>
    public bool TierColors { get; init; } = true;

    /// <summary>Acento de los bits cuando no se usan los colores de gema. Vacío = el del tema.</summary>
    public string BitsColor { get; init; } = "";

    /// <summary>Acento de los canjes. Vacío = morado de Twitch.</summary>
    public string RedeemColor { get; init; } = "";

    /// <summary>Aviso sonoro (solo la página web).</summary>
    /// <summary>Enseñar qué efecto lanza en el juego (según las reglas de Twitch).</summary>
    public bool ShowEffect { get; init; } = true;

    /// <summary>Texto del efecto; <c>{effect}</c> es su nombre.</summary>
    public string EffectText { get; init; } = DefaultEffectText;

    public const string DefaultEffectText = "{effect}";

    public bool Sound { get; init; }

    public double Volume { get; init; } = 0.5;

    /// <summary>Opacidad de toda la alerta (0.1–1).</summary>
    public double Opacity { get; init; } = 1;

    /// <summary>Opacidad propia del fondo (0 = la general, con un mínimo del 85 %).</summary>
    public double BackgroundOpacity { get; init; }

    public static TwitchAlertDesign Default { get; } = new();

    public TwitchAlertDesign Normalized() => this with
    {
        Position = DesignRules.Pick(Position, AlertDesign.PositionTop, AlertDesign.PositionCenter, AlertDesign.PositionBottom),
        Style = DesignRules.Pick(Style, AlertDesign.StyleBanner, AlertDesign.StyleCard, AlertDesign.StyleMinimal),
        Enter = DesignRules.Pick(Enter, AlertDesign.EnterPop, AlertDesign.EnterDrop, AlertDesign.EnterSlide, AlertDesign.EnterFade),
        DurationSeconds = DesignRules.Clamp(DurationSeconds, 2, 30, 6),
        IconSize = DesignRules.Clamp(IconSize, 40, 220, 84),
        MinBits = Math.Clamp(MinBits, 0, 1_000_000),
        BigBits = Math.Clamp(BigBits, 0, 1_000_000),
        MinCost = Math.Clamp(MinCost, 0, 10_000_000),
        BitsText = DesignRules.Text(BitsText, DefaultBitsText),
        RedeemText = DesignRules.Text(RedeemText, DefaultRedeemText),
        EffectText = DesignRules.Text(EffectText, DefaultEffectText),
        BitsColor = DesignRules.Color(BitsColor),
        RedeemColor = DesignRules.Color(RedeemColor),
        Volume = DesignRules.Clamp(Volume, 0.05, 1, 0.5),
        Opacity = DesignRules.Opacity(Opacity),
        BackgroundOpacity = DesignRules.BackgroundOpacity(BackgroundOpacity),
    };

    /// <summary>¿Se enseña? Filtra por tipo, bits mínimos y coste mínimo.</summary>
    public bool Accepts(string kind, int amount) => kind switch
    {
        TwitchOverlayKinds.Bits => ShowBits && amount > 0 && amount >= MinBits,
        TwitchOverlayKinds.Redeem => ShowRedemptions && amount >= MinCost,
        _ => false,
    };

    /// <summary>Un cheer grande (confeti y +50 % de tiempo). Los canjes nunca lo son.</summary>
    public bool IsBig(string kind, int amount) => kind == TwitchOverlayKinds.Bits && BigBits > 0 && amount >= BigBits;

    public TimeSpan Duration(bool big) => TimeSpan.FromSeconds(DurationSeconds * (big ? 1.5 : 1));

    /// <summary>La línea bajo el nombre con los huecos rellenos.</summary>
    public string Line(string kind, int amount, string reward)
    {
        var text = kind == TwitchOverlayKinds.Redeem ? RedeemText : BitsText;
        var n = Math.Max(0, amount).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        return text
            .Replace("{bits}", n, StringComparison.OrdinalIgnoreCase)
            .Replace("{cost}", n, StringComparison.OrdinalIgnoreCase)
            .Replace("{reward}", string.IsNullOrWhiteSpace(reward) ? "una recompensa" : reward.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>La línea del efecto («Curar»), o vacía si no hay efecto o no se enseña.</summary>
    public string EffectLine(string? effect) =>
        !ShowEffect || string.IsNullOrWhiteSpace(effect)
            ? ""
            : EffectText.Replace("{effect}", effect.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Si el texto del canje ya lleva el coste, no se repite en la píldora.</summary>
    public bool CostInText => RedeemText.Contains("{cost}", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Color de acento (#RRGGBB o vacío = el del tema). Bits: el de su gema o <see cref="BitsColor"/>.
    /// Canjes: <see cref="RedeemColor"/> o el morado de Twitch.
    /// </summary>
    public string AccentFor(string kind, int amount)
    {
        if (kind == TwitchOverlayKinds.Redeem)
        {
            return RedeemColor.Length > 0 ? RedeemColor : TwitchPurple;
        }

        return TierColors ? BitsTier.For(amount).Color : BitsColor;
    }

    public double ResolveBackground(double general) =>
        BackgroundOpacity > 0 ? OverlayOpacity.Background(BackgroundOpacity, general) : Math.Max(general, 0.85);

    /// <summary>
    /// El mensaje de un cheer sin los «cheermotes» (<c>Cheer100</c>, <c>Kappa50</c>…), que ya se cuentan en los bits.
    /// Recorta a 140 caracteres.
    /// </summary>
    public static string CleanMessage(string? message)
    {
        var text = CheermoteRegex().Replace(message ?? "", " ");
        text = SpacesRegex().Replace(text, " ").Trim();
        return text.Length > 140 ? text[..140].TrimEnd() + "…" : text;
    }

    [GeneratedRegex(@"(?<![\p{L}\p{N}])[A-Za-z]+\d+(?![\p{L}\p{N}])")]
    private static partial Regex CheermoteRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();
}

/// <summary>
/// Panel de Twitch fijo en pantalla: meta de bits con barra, top de bits y últimos canjes de puntos. Cada bloque se
/// puede apagar; se colocan en columna o en fila.
/// </summary>
public sealed record TwitchBoardDesign
{
    public const string LayoutColumn = "column";
    public const string LayoutRow = "row";

    public const string DefaultGoalTitle = "Meta de bits";
    public const string DefaultTopTitle = "Top bits";
    public const string DefaultRedeemTitle = "Últimos canjes";
    public const string DefaultMenuTitle = "Bits y efectos";

    /// <summary><c>column</c> (bloques uno debajo de otro) o <c>row</c> (en fila).</summary>
    public string Layout { get; init; } = LayoutColumn;

    public bool ShowGoal { get; init; } = true;
    public string GoalTitle { get; init; } = DefaultGoalTitle;

    /// <summary>Bits para completar la meta (1–10 000 000).</summary>
    public int GoalTarget { get; init; } = 1000;

    /// <summary>Al llegar a la meta sigue contando por encima (120 %…) en vez de quedarse llena.</summary>
    public bool GoalOverflow { get; init; } = true;

    public bool ShowTop { get; init; } = true;
    public string TopTitle { get; init; } = DefaultTopTitle;

    /// <summary>Puestos del top (1–10).</summary>
    public int TopCount { get; init; } = 3;

    public bool ShowRedeems { get; init; } = true;
    public string RedeemTitle { get; init; } = DefaultRedeemTitle;

    /// <summary>Canjes a la vista (1–10).</summary>
    public int RedeemCount { get; init; } = 3;

    /// <summary>Enseña el coste de cada canje.</summary>
    public bool ShowCost { get; init; } = true;

    /// <summary>Grosor de la barra de la meta (3–24).</summary>
    public double BarThickness { get; init; } = 10;

    /// <summary>Un brillo recorre la barra.</summary>
    public bool BarShine { get; init; } = true;

    /// <summary>La barra toma el color de la gema del total (gris → rojo) en vez del acento.</summary>
    public bool TierColors { get; init; }

    /// <summary>Tabla de efectos: qué hace cada tramo de bits y cada recompensa (las reglas de Twitch del juego).</summary>
    public bool ShowMenu { get; init; } = true;

    public string MenuTitle { get; init; } = DefaultMenuTitle;

    /// <summary>Filas de la tabla a la vista a la vez (1–12). Si hay más y se rota, se van turnando.</summary>
    public int MenuCount { get; init; } = 6;

    /// <summary>Si hay más filas que <see cref="MenuCount"/>, se turnan por páginas (como el panel de regalos).</summary>
    public bool MenuRotate { get; init; } = true;

    /// <summary>Segundos que se queda cada página de la tabla (2–60).</summary>
    public double MenuRotateSeconds { get; init; } = 6;

    /// <summary>Transición al cambiar de página: <c>fade</c>, <c>slide</c>, <c>zoom</c>, <c>flip</c> o <c>none</c>.</summary>
    public string MenuTransition { get; init; } = GiftBoard.TransitionFade;

    /// <summary>Duración de la transición en milisegundos (150–2000).</summary>
    public int MenuTransitionMs { get; init; } = 600;

    /// <summary>Barra fina bajo la tabla que se llena hasta el siguiente cambio.</summary>
    public bool MenuShowProgress { get; init; } = true;

    /// <summary>Si la fila que activa alguien no está a la vista, se salta a su página.</summary>
    public bool MenuJumpToHit { get; init; } = true;

    /// <summary>Incluir los tramos de bits.</summary>
    public bool MenuBits { get; init; } = true;

    /// <summary>Incluir las recompensas de puntos del canal.</summary>
    public bool MenuRewards { get; init; } = true;

    /// <summary>Al completar la meta: <c>confetti</c>, <c>glow</c> o <c>none</c>.</summary>
    public string Celebrate { get; init; } = GoalDesign.CelebrateConfetti;

    /// <summary>Letra de los títulos de bloque (10–36). 0 = la general de los overlays.</summary>
    public double TitleSize { get; init; }

    /// <summary>Letra de las filas: top, canjes y tabla de efectos (10–32). 0 = la general.</summary>
    public double TextSize { get; init; }

    /// <summary>Letra del número de la meta (14–80). 0 = automática (según el número general).</summary>
    public double NumberSize { get; init; }

    /// <summary>Color de los títulos (#RRGGBB). Vacío = el general.</summary>
    public string TitleColor { get; init; } = "";

    /// <summary>Color de los nombres y los efectos. Vacío = el general.</summary>
    public string TextColor { get; init; } = "";

    /// <summary>Color del número de la meta. Vacío = el general.</summary>
    public string NumberColor { get; init; } = "";

    /// <summary>Ancho mínimo de cada bloque (160–600).</summary>
    public double BlockWidth { get; init; } = 240;

    /// <summary>Separación entre bloques (0–40).</summary>
    public double Gap { get; init; } = 14;

    /// <summary>Redondeo de los bloques (0–40).</summary>
    public double CornerRadius { get; init; } = 14;

    /// <summary>Acento. Vacío = morado de Twitch.</summary>
    public string AccentColor { get; init; } = "";

    public double Opacity { get; init; } = 1;

    /// <summary>Opacidad propia del fondo (0 = la general).</summary>
    public double BackgroundOpacity { get; init; }

    public static TwitchBoardDesign Default { get; } = new();

    public TwitchBoardDesign Normalized() => this with
    {
        Layout = DesignRules.Pick(Layout, LayoutColumn, LayoutRow),
        GoalTitle = DesignRules.Text(GoalTitle, DefaultGoalTitle, 40),
        GoalTarget = Math.Clamp(GoalTarget, 1, 10_000_000),
        TopTitle = DesignRules.Text(TopTitle, DefaultTopTitle, 40),
        TopCount = Math.Clamp(TopCount, 1, 10),
        RedeemTitle = DesignRules.Text(RedeemTitle, DefaultRedeemTitle, 40),
        RedeemCount = Math.Clamp(RedeemCount, 1, 10),
        MenuTitle = DesignRules.Text(MenuTitle, DefaultMenuTitle, 40),
        MenuCount = Math.Clamp(MenuCount, 1, 12),
        MenuRotateSeconds = DesignRules.Clamp(MenuRotateSeconds, 2, 60, 6),
        MenuTransition = DesignRules.Transition(MenuTransition),
        MenuTransitionMs = MenuTransitionMs <= 0 ? 600 : Math.Clamp(MenuTransitionMs, 150, 2000),
        TitleSize = Size(TitleSize, 10, 36),
        TextSize = Size(TextSize, 10, 32),
        NumberSize = Size(NumberSize, 14, 80),
        TitleColor = DesignRules.Color(TitleColor),
        TextColor = DesignRules.Color(TextColor),
        NumberColor = DesignRules.Color(NumberColor),
        BlockWidth = DesignRules.Clamp(BlockWidth, 160, 600, 240),
        Gap = DesignRules.Clamp(Gap, 0, 40, 14, allowZero: true),
        CornerRadius = DesignRules.Clamp(CornerRadius, 0, 40, 14, allowZero: true),
        BarThickness = DesignRules.Clamp(BarThickness, 3, 24, 10),
        Celebrate = DesignRules.Pick(Celebrate, GoalDesign.CelebrateConfetti, GoalDesign.CelebrateGlow, GoalDesign.CelebrateNone),
        AccentColor = DesignRules.Color(AccentColor),
        Opacity = DesignRules.Opacity(Opacity),
        BackgroundOpacity = DesignRules.BackgroundOpacity(BackgroundOpacity),
    };

    /// <summary>0 (usar el general) o el tamaño dentro de su rango.</summary>
    private static double Size(double value, double min, double max) =>
        double.IsNaN(value) || double.IsInfinity(value) || value <= 0 ? 0 : Math.Clamp(value, min, max);

    /// <summary>Letra de los títulos: la propia o la general.</summary>
    public double ResolveTitleSize(double general) => TitleSize > 0 ? TitleSize : general;

    /// <summary>Letra de las filas: la propia o la general.</summary>
    public double ResolveTextSize(double general) => TextSize > 0 ? TextSize : general;

    /// <summary>Letra del número de la meta: la propia o el 42 % del número general.</summary>
    public double ResolveNumberSize(double generalNumber) => NumberSize > 0 ? NumberSize : Math.Round(generalNumber * 0.42, 1);

    /// <summary>¿La tabla de efectos se turna? Solo si está activado y hay más filas que huecos.</summary>
    public bool MenuRotates(int rows) => MenuRotate && rows > MenuCount;

    /// <summary>Acento efectivo: el elegido o el morado de Twitch.</summary>
    public string Accent => AccentColor.Length > 0 ? AccentColor : TwitchAlertDesign.TwitchPurple;

    /// <summary>Color de la barra: la gema del total o el acento.</summary>
    public string BarColor(int total) => TierColors ? BitsTier.For(Math.Max(1, total)).Color : Accent;

    /// <summary>Progreso de la meta 0–1 (llena al llegar).</summary>
    public double Fraction(int total) => Math.Clamp(total / (double)GoalTarget, 0, 1);

    /// <summary>Lo que se lee bajo la barra: «640 / 1.000» (o «1.200 / 1.000» si sigue contando por encima).</summary>
    public string Progress(int total)
    {
        var shown = GoalOverflow ? total : Math.Min(total, GoalTarget);
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        return $"{shown.ToString("N0", ci)} / {GoalTarget.ToString("N0", ci)}";
    }

    /// <summary>Porcentaje entero; con <see cref="GoalOverflow"/> puede pasar de 100.</summary>
    public int Percent(int total)
    {
        var p = (int)Math.Floor(total * 100.0 / GoalTarget);
        return GoalOverflow ? p : Math.Min(100, p);
    }

    /// <summary>¿Este cambio de total cruza la meta?</summary>
    public bool JustCompleted(int before, int after) => before < GoalTarget && after >= GoalTarget;
}

/// <summary>
/// Una fila de la tabla de efectos de Twitch: un tramo de bits («desde 500 bits») o una recompensa de puntos, con el
/// nombre de lo que hace en el juego.
/// </summary>
/// <remarks>
/// <see cref="Hidden"/>: la regla existe pero se quitó de la tabla. Se manda igualmente para reconocer qué tramo activa
/// un cheer (si no, un tramo oculto haría iluminar el de debajo), pero no se pinta.
/// </remarks>
public sealed record TwitchMenuItem(string Kind, int Amount, string Title, string Effect, bool Hidden = false);

/// <summary>Nombres propios de los overlays de Twitch: sin saltos de línea ni espacios de más y como mucho 40 letras.</summary>
public static class OverlayNames
{
    public const int MaxLength = 40;

    public static string Clean(string? name)
    {
        var text = string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length > MaxLength ? text[..MaxLength].TrimEnd() : text;
    }
}

/// <summary>Arma la tabla de efectos de Twitch a partir de las reglas del juego activo.</summary>
public static class TwitchEffectMenu
{
    /// <summary>Nombre de lo que hace un plan: «Curar», o «Curar + Impulso» si lanza varios (como mucho tres).</summary>
    public static string Label(HiveShock.Configuration.EffectPlan? plan, HiveShock.Configuration.EffectCatalog effects)
    {
        if (plan == null || plan.IsEmpty)
        {
            return "";
        }

        var names = plan.Steps
            .Select(s => effects.Describe(s.EffectId))
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var shown = string.Join(" + ", names.Take(3));
        return names.Count > 3 ? shown + " +" + (names.Count - 3) : shown;
    }

    /// <summary>El nombre que se enseña: el propio de la regla o, si no tiene, el de sus efectos.</summary>
    public static string Name(string? overlayName, HiveShock.Configuration.EffectPlan? plan, HiveShock.Configuration.EffectCatalog effects)
    {
        var own = OverlayNames.Clean(overlayName);
        return own.Length > 0 ? own : Label(plan, effects);
    }

    /// <summary>
    /// Tramos de bits (de menos a más) y después las recompensas, solo los que hacen algo. Los que se quitaron de la
    /// tabla van marcados como <see cref="TwitchMenuItem.Hidden"/>.
    /// </summary>
    public static IReadOnlyList<TwitchMenuItem> Build(
        HiveShock.Configuration.GiftRuntimeConfig config, HiveShock.Configuration.EffectCatalog effects)
    {
        var items = new List<TwitchMenuItem>();
        foreach (var bits in config.TwitchBits.Where(b => b.Min > 0 && !b.EffectivePlan.IsEmpty).OrderBy(b => b.Min))
        {
            items.Add(new TwitchMenuItem(TwitchOverlayKinds.Bits, bits.Min, "", Name(bits.OverlayName, bits.EffectivePlan, effects),
                !bits.ShowInOverlay));
        }

        foreach (var reward in config.TwitchRewards.Where(r => !r.EffectivePlan.IsEmpty))
        {
            var title = string.IsNullOrWhiteSpace(reward.Title) ? reward.RewardId : reward.Title.Trim();
            if (title.Length > 0)
            {
                items.Add(new TwitchMenuItem(TwitchOverlayKinds.Redeem, 0, title, Name(reward.OverlayName, reward.EffectivePlan, effects),
                    !reward.ShowInOverlay));
            }
        }

        return items;
    }

    /// <summary>Las filas que entran en la tabla según su diseño (tramos de bits y/o recompensas), todas las páginas.</summary>
    public static IReadOnlyList<TwitchMenuItem> Filtered(IReadOnlyList<TwitchMenuItem> items, TwitchBoardDesign design) =>
        items.Where(i => !i.Hidden && (i.Kind == TwitchOverlayKinds.Bits ? design.MenuBits : design.MenuRewards)).ToList();

    /// <summary>Las filas a la vista: la primera página (o solo las que caben, sin rotación).</summary>
    public static IReadOnlyList<TwitchMenuItem> Visible(IReadOnlyList<TwitchMenuItem> items, TwitchBoardDesign design) =>
        Page(Filtered(items, design), design, 0);

    /// <summary>Páginas de la tabla: 1 si no se rota o todo cabe.</summary>
    public static int PageCount(int rows, TwitchBoardDesign design) =>
        design.MenuRotates(rows) ? (rows + design.MenuCount - 1) / design.MenuCount : 1;

    /// <summary>Las filas de una página (de las ya filtradas); el índice da la vuelta.</summary>
    public static IReadOnlyList<TwitchMenuItem> Page(IReadOnlyList<TwitchMenuItem> filtered, TwitchBoardDesign design, int page)
    {
        var pages = PageCount(filtered.Count, design);
        var p = ((page % pages) + pages) % pages;
        return filtered.Skip(p * design.MenuCount).Take(design.MenuCount).ToList();
    }

    /// <summary>La página donde está una fila (de las ya filtradas), o -1.</summary>
    public static int PageOf(IReadOnlyList<TwitchMenuItem> filtered, TwitchBoardDesign design, TwitchMenuItem item)
    {
        var i = filtered.ToList().IndexOf(item);
        return i < 0 ? -1 : design.MenuRotates(filtered.Count) ? i / design.MenuCount : 0;
    }

    /// <summary>
    /// La fila que activa un evento: el tramo de bits más alto alcanzado o la recompensa con ese nombre. Se busca en
    /// todas (también las ocultas): si la que activa está oculta, no se ilumina ninguna.
    /// </summary>
    public static TwitchMenuItem? Match(IReadOnlyList<TwitchMenuItem> items, string kind, int amount, string? title)
    {
        if (kind == TwitchOverlayKinds.Bits)
        {
            return items.Where(i => i.Kind == TwitchOverlayKinds.Bits && amount >= i.Amount).MaxBy(i => i.Amount);
        }

        var name = (title ?? "").Trim();
        return items.FirstOrDefault(i => i.Kind == TwitchOverlayKinds.Redeem &&
                                         string.Equals(i.Title, name, StringComparison.CurrentCultureIgnoreCase));
    }
}

/// <summary>Un espectador del top con sus bits.</summary>
public sealed record TwitchCheerer(string User, int Bits);

/// <summary>Un canje de puntos reciente.</summary>
public sealed record TwitchRedeemEntry(string User, string Reward, int Cost, DateTimeOffset At);

/// <summary>
/// Lo que pinta el panel de Twitch: bits de la sesión, el top y los últimos canjes. Inmutable: cada evento devuelve
/// uno nuevo, así se puede guardar en preferencias y publicar sin carreras.
/// </summary>
public sealed record TwitchTally
{
    /// <summary>Espectadores que se recuerdan para el top (más que los que se enseñan).</summary>
    public const int MaxCheerers = 50;

    /// <summary>Canjes que se recuerdan.</summary>
    public const int MaxRedeems = 10;

    public int BitsTotal { get; init; }

    /// <summary>Bits por espectador, de más a menos.</summary>
    public IReadOnlyList<TwitchCheerer> Cheerers { get; init; } = [];

    /// <summary>Canjes, el más reciente primero.</summary>
    public IReadOnlyList<TwitchRedeemEntry> Redeems { get; init; } = [];

    public string LastCheerUser { get; init; } = "";
    public int LastCheerBits { get; init; }

    public static TwitchTally Empty { get; } = new();

    public TwitchTally AddCheer(string user, int bits)
    {
        if (bits <= 0)
        {
            return this;
        }

        var name = string.IsNullOrWhiteSpace(user) ? "Anónimo" : user.Trim();
        var list = (Cheerers ?? []).ToList();
        var i = list.FindIndex(c => string.Equals(c.User, name, StringComparison.OrdinalIgnoreCase));
        if (i >= 0)
        {
            list[i] = list[i] with { Bits = list[i].Bits + bits };
        }
        else
        {
            list.Add(new TwitchCheerer(name, bits));
        }

        return this with
        {
            BitsTotal = checked(BitsTotal + bits),
            Cheerers = list.OrderByDescending(c => c.Bits).Take(MaxCheerers).ToList(),
            LastCheerUser = name,
            LastCheerBits = bits,
        };
    }

    public TwitchTally AddRedeem(string user, string reward, int cost, DateTimeOffset? at = null)
    {
        var entry = new TwitchRedeemEntry(
            string.IsNullOrWhiteSpace(user) ? "Alguien" : user.Trim(),
            string.IsNullOrWhiteSpace(reward) ? "Recompensa" : reward.Trim(),
            Math.Max(0, cost),
            at ?? DateTimeOffset.UtcNow);
        return this with { Redeems = new[] { entry }.Concat(Redeems ?? []).Take(MaxRedeems).ToList() };
    }

    public IReadOnlyList<TwitchCheerer> Top(int count) => (Cheerers ?? []).Take(Math.Max(0, count)).ToList();

    public IReadOnlyList<TwitchRedeemEntry> Recent(int count) => (Redeems ?? []).Take(Math.Max(0, count)).ToList();

    /// <summary>Copia sana (un JSON editado a mano no rompe nada).</summary>
    public TwitchTally Normalized() => this with
    {
        BitsTotal = Math.Max(0, BitsTotal),
        Cheerers = (Cheerers ?? []).Where(c => c is { Bits: > 0 } && !string.IsNullOrWhiteSpace(c.User))
            .OrderByDescending(c => c.Bits).Take(MaxCheerers).ToList(),
        Redeems = (Redeems ?? []).Where(r => r != null).Take(MaxRedeems).ToList(),
        LastCheerUser = LastCheerUser ?? "",
        LastCheerBits = Math.Max(0, LastCheerBits),
    };
}
