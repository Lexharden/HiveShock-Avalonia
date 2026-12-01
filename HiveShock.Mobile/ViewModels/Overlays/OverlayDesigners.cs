using System.Text.Json.Nodes;
using HiveShock.Overlays;

namespace HiveShock.Mobile.ViewModels.Overlays;

/// <summary>
/// Qué se puede ajustar de cada overlay en el móvil, agrupado como en el escritorio. Los valores válidos son las
/// constantes de los diseños de Core: lo que se elige aquí se ve igual en la página web y en el escritorio.
/// </summary>
internal static class OverlayDesigners
{
    private static readonly (string, string)[] Transitions =
    [
        ("Fundido", GiftBoard.TransitionFade), ("Deslizar", GiftBoard.TransitionSlide), ("Zoom", GiftBoard.TransitionZoom),
        ("Girar", GiftBoard.TransitionFlip), ("Ninguna", GiftBoard.TransitionNone),
    ];

    private static readonly (string, string)[] Positions =
    [
        ("Arriba", AlertDesign.PositionTop), ("Centro", AlertDesign.PositionCenter), ("Abajo", AlertDesign.PositionBottom),
    ];

    private static readonly (string, string)[] AlertStyles =
    [
        ("Banner", AlertDesign.StyleBanner), ("Tarjeta", AlertDesign.StyleCard), ("Mínima", AlertDesign.StyleMinimal),
    ];

    private static readonly (string, string)[] Entrances =
    [
        ("Caer", AlertDesign.EnterDrop), ("Saltar", AlertDesign.EnterPop), ("Deslizar", AlertDesign.EnterSlide),
        ("Fundido", AlertDesign.EnterFade),
    ];

    private static readonly (string, string)[] Celebrations =
    [
        ("Confeti", GoalDesign.CelebrateConfetti), ("Brillo", GoalDesign.CelebrateGlow), ("Nada", GoalDesign.CelebrateNone),
    ];

    /// <summary>Opacidad de todo el overlay y del fondo de sus tarjetas (0 = la del aspecto general).</summary>
    private static DesignSection Transparency() => new("Transparencia",
    [
        new NumberField(nameof(CounterDesign.Opacity), "Opacidad del overlay", OverlayOpacity.Min, 1, 0.05,
            "Todo el overlay, texto incluido.") { Percent = true },
        new NumberField(nameof(CounterDesign.BackgroundOpacity), "Opacidad del fondo", 0, 1, 0.05,
            "Solo las tarjetas. Al mínimo usa la del aspecto general.") { Percent = true, ZeroText = "La general" },
    ]);

    private static JsonObject Values(params (string Key, object Value)[] values)
    {
        var obj = new JsonObject();
        foreach (var (key, value) in values)
        {
            obj[key] = JsonValue.Create(value);
        }

        return obj;
    }

    // ------------------------------------------------------------------ aspecto general

    public static OverlayDesignerViewModel Look(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            "Aspecto general",
            "Tamaño, colores y fondo comunes a todos los overlays. Cada overlay puede cambiar su color y su transparencia.",
            () => "",
            [
                new DesignSection("Tamaño",
                [
                    new NumberField(nameof(OverlayLookSettings.Scale), "Escala", 1, 3, 0.1, "Todo más grande o más pequeño.") { Unit = "×" },
                    new NumberField(nameof(OverlayLookSettings.NumberSize), "Número del contador", 28, 140, 2) { Unit = "px" },
                    new NumberField(nameof(OverlayLookSettings.TitleSize), "Títulos", 10, 36, 1) { Unit = "px" },
                    new NumberField(nameof(OverlayLookSettings.GiftNameSize), "Nombres de regalos", 10, 32, 1) { Unit = "px" },
                    new ChoiceField(nameof(OverlayLookSettings.Align), "Alineación",
                        [("Centrado", OverlayLookSettings.AlignCenter), ("Izquierda", OverlayLookSettings.AlignLeft)]),
                ]),
                new DesignSection("Fondo",
                [
                    new ToggleField(nameof(OverlayLookSettings.ShowBackground), "Tarjeta de fondo", "Apagado, solo se ve el contenido."),
                    new NumberField(nameof(OverlayLookSettings.BackgroundOpacity), "Opacidad del fondo", 0.15, 1, 0.05)
                        { Percent = true, ShowIf = nameof(OverlayLookSettings.ShowBackground) },
                    new ColorField(nameof(OverlayLookSettings.BackgroundColor), "Color del fondo", "Azul noche")
                        { ShowIf = nameof(OverlayLookSettings.ShowBackground) },
                ]),
                new DesignSection("Colores del texto",
                [
                    new ColorField(nameof(OverlayLookSettings.NumberColor), "Números", "Blanco"),
                    new ColorField(nameof(OverlayLookSettings.TitleColor), "Títulos", "Gris claro"),
                    new ColorField(nameof(OverlayLookSettings.GiftColor), "Nombres de regalos", "Blanco"),
                ]),
                new DesignSection("Títulos",
                [
                    new TextField(nameof(OverlayLookSettings.CounterTitle), "Título del contador", "Muertes o Vidas, según el modo", maxLength: 40),
                    new ToggleField(nameof(OverlayLookSettings.ShowGiftsTitle), "Título en el panel de regalos"),
                    new TextField(nameof(OverlayLookSettings.GiftsTitle), "Texto del título", "Regalos", maxLength: 40)
                        { ShowIf = nameof(OverlayLookSettings.ShowGiftsTitle) },
                ]),
            ],
            () => o.Current.Look,
            look => o.Set(p => p with { Look = look }),
            OverlayLookSettings.Default,
            o.CopyUrl)
        .WithPreset("Sin fondo", Values((nameof(OverlayLookSettings.ShowBackground), false)))
        .WithPreset("Cristal", Values((nameof(OverlayLookSettings.ShowBackground), true), (nameof(OverlayLookSettings.BackgroundOpacity), 0.55)))
        .WithPreset("Sólido", Values((nameof(OverlayLookSettings.ShowBackground), true), (nameof(OverlayLookSettings.BackgroundOpacity), 1.0)))
        .WithPreset("Grande", Values((nameof(OverlayLookSettings.Scale), 2.0)));

    // ------------------------------------------------------------------ alertas

    public static OverlayDesignerViewModel Alerts(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            "Alertas",
            "Avisos de regalos y seguidores de TikTok. Los regalos caros salen más grandes y con confeti.",
            () => o.UrlOf(OverlaysViewModel.KeyAlerts),
            [
                new DesignSection("Estilo",
                [
                    new ChoiceField(nameof(AlertDesign.Style), "Estilo", AlertStyles),
                    new ChoiceField(nameof(AlertDesign.Position), "Posición", Positions),
                    new ChoiceField(nameof(AlertDesign.Enter), "Entrada", Entrances),
                    new NumberField(nameof(AlertDesign.DurationSeconds), "Duración", 2, 30, 1) { Unit = "s" },
                    new NumberField(nameof(AlertDesign.ImageSize), "Tamaño de la imagen", 40, 220, 4) { Unit = "px" },
                    new ColorField(nameof(AlertDesign.AccentColor), "Color de acento", "El del tema"),
                ]),
                new DesignSection("Qué se avisa",
                [
                    new ToggleField(nameof(AlertDesign.ShowGifts), "Regalos"),
                    new IntField(nameof(AlertDesign.MinDiamonds), "Solo regalos desde (diamantes)", 0, 1_000_000,
                        "0 = todos.") { ShowIf = nameof(AlertDesign.ShowGifts) },
                    new IntField(nameof(AlertDesign.BigDiamonds), "Regalo grande desde (diamantes)", 0, 1_000_000,
                        "Sale más grande y con confeti. 0 = nunca.") { ShowIf = nameof(AlertDesign.ShowGifts) },
                    new ToggleField(nameof(AlertDesign.ShowFollows), "Seguidores nuevos"),
                ]),
                new DesignSection("Textos",
                [
                    new TextField(nameof(AlertDesign.GiftText), "Regalo", AlertDesign.DefaultGiftText,
                        "{gift} es el nombre del regalo. Delante va el usuario."),
                    new TextField(nameof(AlertDesign.FollowText), "Seguidor", AlertDesign.DefaultFollowText),
                ]),
                new DesignSection("Sonido",
                [
                    new ToggleField(nameof(AlertDesign.Sound), "Aviso sonoro", "Suena en OBS (actívale el audio a la fuente)."),
                    new NumberField(nameof(AlertDesign.Volume), "Volumen", 0.05, 1, 0.05) { Percent = true, ShowIf = nameof(AlertDesign.Sound) },
                ]),
                Transparency(),
            ],
            () => o.Current.Alerts,
            d => o.Set(p => p with { Alerts = d }),
            AlertDesign.Default,
            o.CopyUrl)
        .WithAction("Regalo", () => o.TestGiftAlert(big: false))
        .WithAction("Regalo grande", () => o.TestGiftAlert(big: true))
        .WithAction("Seguidor", o.TestFollowAlert)
        .WithPreset("Banner", Values((nameof(AlertDesign.Style), AlertDesign.StyleBanner), (nameof(AlertDesign.Position), AlertDesign.PositionTop), (nameof(AlertDesign.Enter), AlertDesign.EnterDrop)))
        .WithPreset("Centro", Values((nameof(AlertDesign.Style), AlertDesign.StyleCard), (nameof(AlertDesign.Position), AlertDesign.PositionCenter), (nameof(AlertDesign.Enter), AlertDesign.EnterPop)))
        .WithPreset("Discreta", Values((nameof(AlertDesign.Style), AlertDesign.StyleMinimal), (nameof(AlertDesign.Position), AlertDesign.PositionBottom), (nameof(AlertDesign.Enter), AlertDesign.EnterFade)));

    // ------------------------------------------------------------------ panel de regalos

    public static OverlayDesignerViewModel Gifts(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            "Panel de regalos",
            "Los regalos marcados «En el panel de regalos» (Reglas → Regalos → un regalo). Si no caben, van rotando.",
            () => o.UrlOf(OverlaysViewModel.KeyGifts),
            [
                new DesignSection("Distribución",
                [
                    new ChoiceField(nameof(GiftBoardSettings.CardStyle), "Tarjetas",
                        [("Mosaico", HiveShock.Overlays.GiftBoard.StyleTile), ("Fila", HiveShock.Overlays.GiftBoard.StyleRow), ("Solo icono", HiveShock.Overlays.GiftBoard.StyleIcon)]),
                    new NumberField(nameof(GiftBoardSettings.Columns), "Columnas", 1, 8, 1) { Integer = true },
                    new NumberField(nameof(GiftBoardSettings.Rows), "Filas", 1, 6, 1) { Integer = true },
                    new NumberField(nameof(GiftBoardSettings.ImageSize), "Tamaño de la imagen", 24, 160, 4) { Unit = "px" },
                    new NumberField(nameof(GiftBoardSettings.Gap), "Separación", 0, 40, 1) { Unit = "px" },
                    new NumberField(nameof(GiftBoardSettings.CornerRadius), "Esquinas redondeadas", 0, 40, 1) { Unit = "px" },
                    new ChoiceField(nameof(GiftBoardSettings.Sort), "Orden",
                        [("El de la lista", HiveShock.Overlays.GiftBoard.SortManual), ("Baratos primero", HiveShock.Overlays.GiftBoard.SortCheap),
                         ("Caros primero", HiveShock.Overlays.GiftBoard.SortExpensive), ("Por nombre", HiveShock.Overlays.GiftBoard.SortName)]),
                    new ToggleField(nameof(GiftBoardSettings.ShowNames), "Nombres"),
                    new ToggleField(nameof(GiftBoardSettings.ShowDiamonds), "Diamantes"),
                    new ColorField(nameof(GiftBoardSettings.AccentColor), "Color de acento", "El del tema"),
                ]),
                new DesignSection("Rotación",
                [
                    new ToggleField(nameof(GiftBoardSettings.Rotate), "Rotar si no caben"),
                    new ChoiceField(nameof(GiftBoardSettings.RotateMode), "Cómo rota",
                        [("Página entera", HiveShock.Overlays.GiftBoard.RotatePage), ("Uno a uno", HiveShock.Overlays.GiftBoard.RotateSlot)])
                        { ShowIf = nameof(GiftBoardSettings.Rotate) },
                    new NumberField(nameof(GiftBoardSettings.RotateSeconds), "Cada", 2, 60, 1) { Unit = "s", ShowIf = nameof(GiftBoardSettings.Rotate) },
                    new ChoiceField(nameof(GiftBoardSettings.Transition), "Transición", Transitions) { ShowIf = nameof(GiftBoardSettings.Rotate) },
                    new NumberField(nameof(GiftBoardSettings.TransitionMs), "Duración de la transición", 150, 2000, 50)
                        { Integer = true, Unit = "ms", ShowIf = nameof(GiftBoardSettings.Rotate) },
                    new ToggleField(nameof(GiftBoardSettings.Stagger), "Escalonada", "Las tarjetas entran una tras otra."),
                ]),
                new DesignSection("Animación",
                [
                    new ToggleField(nameof(GiftBoardSettings.IdleFloat), "Flotar en reposo"),
                    new ChoiceField(nameof(GiftBoardSettings.HitEffect), "Al recibir un regalo",
                        [("Latido", HiveShock.Overlays.GiftBoard.HitPulse), ("Brillo", HiveShock.Overlays.GiftBoard.HitGlow),
                         ("Temblor", HiveShock.Overlays.GiftBoard.HitShake), ("Nada", HiveShock.Overlays.GiftBoard.HitNone)]),
                    new ToggleField(nameof(GiftBoardSettings.JumpToHit), "Saltar a su página", "Si el regalo no está a la vista, se enseña."),
                    new ToggleField(nameof(GiftBoardSettings.ShowProgress), "Barra de la rotación"),
                ]),
                Transparency(),
            ],
            () => o.Current.GiftBoard,
            d => o.Set(p => p with { GiftBoard = d }),
            GiftBoardSettings.Default,
            o.CopyUrl)
        .WithAction("Resaltar un regalo", o.TestHighlight)
        .WithPreset("Mosaico 3×2", Values((nameof(GiftBoardSettings.CardStyle), HiveShock.Overlays.GiftBoard.StyleTile), (nameof(GiftBoardSettings.Columns), 3), (nameof(GiftBoardSettings.Rows), 2)))
        .WithPreset("Lista", Values((nameof(GiftBoardSettings.CardStyle), HiveShock.Overlays.GiftBoard.StyleRow), (nameof(GiftBoardSettings.Columns), 1), (nameof(GiftBoardSettings.Rows), 5)))
        .WithPreset("Tira de iconos", Values((nameof(GiftBoardSettings.CardStyle), HiveShock.Overlays.GiftBoard.StyleIcon), (nameof(GiftBoardSettings.Columns), 6), (nameof(GiftBoardSettings.Rows), 1)));

    // ------------------------------------------------------------------ metas

    public static OverlayDesignerViewModel Goals(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            "Metas",
            "Progreso de las metas de regalos (Reglas → Metas). Al completarse, se celebra.",
            () => o.UrlOf(OverlaysViewModel.KeyGoals),
            [
                new DesignSection("Estilo",
                [
                    new ChoiceField(nameof(GoalDesign.Style), "Estilo",
                        [("Tarjeta", GoalDesign.StyleCard), ("Barra", GoalDesign.StyleBar), ("Anillo", GoalDesign.StyleRing)]),
                    new NumberField(nameof(GoalDesign.Columns), "Columnas", 1, 4, 1) { Integer = true },
                    new NumberField(nameof(GoalDesign.MaxVisible), "Metas a la vista", 1, 8, 1) { Integer = true },
                    new NumberField(nameof(GoalDesign.BarThickness), "Grosor de la barra", 3, 24, 1) { Unit = "px" },
                    new ToggleField(nameof(GoalDesign.BarShine), "Brillo en la barra"),
                    new ColorField(nameof(GoalDesign.AccentColor), "Color de la barra", "El del tema"),
                ]),
                new DesignSection("Qué se ve",
                [
                    new ToggleField(nameof(GoalDesign.ShowIcons), "Imágenes de los regalos"),
                    new ToggleField(nameof(GoalDesign.ShowCount), "Cuenta (3/10)"),
                    new ToggleField(nameof(GoalDesign.ShowPercent), "Porcentaje"),
                    new ToggleField(nameof(GoalDesign.HideCompleted), "Ocultar las completadas"),
                    new ChoiceField(nameof(GoalDesign.Celebrate), "Al completar", Celebrations),
                ]),
                new DesignSection("Rotación",
                [
                    new ToggleField(nameof(GoalDesign.Rotate), "Rotar si no caben"),
                    new NumberField(nameof(GoalDesign.RotateSeconds), "Cada", 2, 60, 1) { Unit = "s", ShowIf = nameof(GoalDesign.Rotate) },
                    new ChoiceField(nameof(GoalDesign.Transition), "Transición", Transitions) { ShowIf = nameof(GoalDesign.Rotate) },
                    new NumberField(nameof(GoalDesign.TransitionMs), "Duración de la transición", 150, 2000, 50)
                        { Integer = true, Unit = "ms", ShowIf = nameof(GoalDesign.Rotate) },
                ]),
                Transparency(),
            ],
            () => o.Current.Goals,
            d => o.Set(p => p with { Goals = d }),
            GoalDesign.Default,
            o.CopyUrl)
        .WithPreset("Tarjetas", Values((nameof(GoalDesign.Style), GoalDesign.StyleCard), (nameof(GoalDesign.Columns), 1)))
        .WithPreset("Barras finas", Values((nameof(GoalDesign.Style), GoalDesign.StyleBar), (nameof(GoalDesign.BarThickness), 6.0)))
        .WithPreset("Anillos", Values((nameof(GoalDesign.Style), GoalDesign.StyleRing), (nameof(GoalDesign.Columns), 3)));

    // ------------------------------------------------------------------ contador

    public static OverlayDesignerViewModel Counter(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            "Contador",
            "Muertes o vidas del juego (Directo → Contador). El título y los tamaños están en Aspecto general.",
            () => o.UrlOf(OverlaysViewModel.KeyCounter),
            [
                new DesignSection("Estilo",
                [
                    new ChoiceField(nameof(CounterDesign.Style), "Estilo",
                        [("Tarjeta", CounterDesign.StyleCard), ("Insignia", CounterDesign.StyleBadge), ("Mínimo", CounterDesign.StyleMinimal)]),
                    new ChoiceField(nameof(CounterDesign.Icon), "Icono",
                        [("Automático", CounterDesign.IconAuto), ("Corazón", CounterDesign.IconHeart), ("Calavera", CounterDesign.IconSkull),
                         ("Estrella", CounterDesign.IconStar), ("Ninguno", CounterDesign.IconNone)]),
                    new ChoiceField(nameof(CounterDesign.TitlePosition), "Título",
                        [("Arriba", CounterDesign.TitleTop), ("Abajo", CounterDesign.TitleBottom), ("Oculto", CounterDesign.TitleHidden)]),
                    new ColorField(nameof(CounterDesign.AccentColor), "Color de acento", "El del tema"),
                ]),
                new DesignSection("Al cambiar",
                [
                    new ChoiceField(nameof(CounterDesign.ChangeAnimation), "Animación",
                        [("Saltar", CounterDesign.ChangePop), ("Rebotar", CounterDesign.ChangeBounce), ("Rodar", CounterDesign.ChangeRoll), ("Ninguna", CounterDesign.ChangeNone)]),
                    new ToggleField(nameof(CounterDesign.FlashOnChange), "Destello"),
                    new ToggleField(nameof(CounterDesign.ShowDelta), "Enseñar +1 / −1"),
                    new IntField(nameof(CounterDesign.WarnAt), "Aviso en rojo con vidas desde", 0, 100_000,
                        "Con vidas, el número se pone en rojo al bajar de aquí. 0 = nunca."),
                ]),
                Transparency(),
            ],
            () => o.Current.Counter,
            d => o.Set(p => p with { Counter = d }),
            CounterDesign.Default,
            o.CopyUrl)
        .WithAction("Sumar 1", () => o.TestCounter(1))
        .WithAction("Restar 1", () => o.TestCounter(-1))
        .WithPreset("Tarjeta", Values((nameof(CounterDesign.Style), CounterDesign.StyleCard), (nameof(CounterDesign.TitlePosition), CounterDesign.TitleTop)))
        .WithPreset("Insignia", Values((nameof(CounterDesign.Style), CounterDesign.StyleBadge), (nameof(CounterDesign.TitlePosition), CounterDesign.TitleHidden)))
        .WithPreset("Solo número", Values((nameof(CounterDesign.Style), CounterDesign.StyleMinimal), (nameof(CounterDesign.Icon), CounterDesign.IconNone)));

    // ------------------------------------------------------------------ Twitch

    public static OverlayDesignerViewModel TwitchAlerts(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            "Alertas de Twitch",
            "Bits y canjes de puntos del canal. Los bits toman el color de su nivel (gris, morado, verde, azul, rojo).",
            () => o.UrlOf(OverlaysViewModel.KeyTwitch),
            [
                new DesignSection("Estilo",
                [
                    new ChoiceField(nameof(TwitchAlertDesign.Style), "Estilo", AlertStyles),
                    new ChoiceField(nameof(TwitchAlertDesign.Position), "Posición", Positions),
                    new ChoiceField(nameof(TwitchAlertDesign.Enter), "Entrada", Entrances),
                    new NumberField(nameof(TwitchAlertDesign.DurationSeconds), "Duración", 2, 30, 1) { Unit = "s" },
                    new NumberField(nameof(TwitchAlertDesign.IconSize), "Tamaño del icono", 40, 220, 4) { Unit = "px" },
                ]),
                new DesignSection("Bits",
                [
                    new ToggleField(nameof(TwitchAlertDesign.ShowBits), "Avisar de los bits"),
                    new IntField(nameof(TwitchAlertDesign.MinBits), "Solo desde (bits)", 0, 1_000_000, "0 = todos.")
                        { ShowIf = nameof(TwitchAlertDesign.ShowBits) },
                    new IntField(nameof(TwitchAlertDesign.BigBits), "Grande desde (bits)", 0, 1_000_000, "Más grande y con confeti. 0 = nunca.")
                        { ShowIf = nameof(TwitchAlertDesign.ShowBits) },
                    new TextField(nameof(TwitchAlertDesign.BitsText), "Texto", TwitchAlertDesign.DefaultBitsText, "{bits} es la cantidad.")
                        { ShowIf = nameof(TwitchAlertDesign.ShowBits) },
                    new ToggleField(nameof(TwitchAlertDesign.TierColors), "Color según el nivel") { ShowIf = nameof(TwitchAlertDesign.ShowBits) },
                    new ColorField(nameof(TwitchAlertDesign.BitsColor), "Color fijo de los bits", "Morado de Twitch",
                        "Se usa con «Color según el nivel» apagado.") { ShowIf = nameof(TwitchAlertDesign.ShowBits) },
                ]),
                new DesignSection("Puntos del canal",
                [
                    new ToggleField(nameof(TwitchAlertDesign.ShowRedemptions), "Avisar de los canjes"),
                    new IntField(nameof(TwitchAlertDesign.MinCost), "Solo desde (puntos)", 0, 10_000_000, "0 = todos.")
                        { ShowIf = nameof(TwitchAlertDesign.ShowRedemptions) },
                    new TextField(nameof(TwitchAlertDesign.RedeemText), "Texto", TwitchAlertDesign.DefaultRedeemText, "{reward} es la recompensa.")
                        { ShowIf = nameof(TwitchAlertDesign.ShowRedemptions) },
                    new ToggleField(nameof(TwitchAlertDesign.ShowCost), "Enseñar el coste") { ShowIf = nameof(TwitchAlertDesign.ShowRedemptions) },
                    new ColorField(nameof(TwitchAlertDesign.RedeemColor), "Color de los canjes", "Morado de Twitch")
                        { ShowIf = nameof(TwitchAlertDesign.ShowRedemptions) },
                ]),
                new DesignSection("Efecto en el juego",
                [
                    new ToggleField(nameof(TwitchAlertDesign.ShowEffect), "Enseñar qué efecto lanza",
                        "Según Reglas → Twitch: el tramo de bits más alto que alcanza, o la regla de la recompensa."),
                    new TextField(nameof(TwitchAlertDesign.EffectText), "Texto", TwitchAlertDesign.DefaultEffectText, "{effect} es el efecto.")
                        { ShowIf = nameof(TwitchAlertDesign.ShowEffect) },
                ]),
                new DesignSection("Mensaje y sonido",
                [
                    new ToggleField(nameof(TwitchAlertDesign.ShowMessage), "Mensaje del espectador", "Sin los cheermotes (Cheer100…)."),
                    new ToggleField(nameof(TwitchAlertDesign.Sound), "Aviso sonoro", "Suena en OBS (actívale el audio a la fuente)."),
                    new NumberField(nameof(TwitchAlertDesign.Volume), "Volumen", 0.05, 1, 0.05) { Percent = true, ShowIf = nameof(TwitchAlertDesign.Sound) },
                ]),
                Transparency(),
            ],
            () => o.Current.TwitchAlerts,
            d => o.Set(p => p with { TwitchAlerts = d }),
            TwitchAlertDesign.Default,
            o.CopyUrl)
        .WithAction("100 bits", () => o.TestTwitch(TwitchOverlayKinds.Bits, 100))
        .WithAction("5000 bits", () => o.TestTwitch(TwitchOverlayKinds.Bits, 5000))
        .WithAction("Canje", () => o.TestTwitch(TwitchOverlayKinds.Redeem, 500))
        .WithPreset("Gemas", Values((nameof(TwitchAlertDesign.Style), AlertDesign.StyleCard), (nameof(TwitchAlertDesign.TierColors), true), (nameof(TwitchAlertDesign.Enter), AlertDesign.EnterPop)))
        .WithPreset("Impacto", Values((nameof(TwitchAlertDesign.Style), AlertDesign.StyleCard), (nameof(TwitchAlertDesign.Position), AlertDesign.PositionCenter), (nameof(TwitchAlertDesign.IconSize), 140.0), (nameof(TwitchAlertDesign.Enter), AlertDesign.EnterDrop)))
        .WithPreset("Discreta", Values((nameof(TwitchAlertDesign.Style), AlertDesign.StyleMinimal), (nameof(TwitchAlertDesign.Position), AlertDesign.PositionBottom), (nameof(TwitchAlertDesign.Enter), AlertDesign.EnterFade)))
        .WithPreset("Morado", Values((nameof(TwitchAlertDesign.TierColors), false), (nameof(TwitchAlertDesign.BitsColor), TwitchAlertDesign.TwitchPurple), (nameof(TwitchAlertDesign.RedeemColor), TwitchAlertDesign.TwitchPurple)));

    public static OverlayDesignerViewModel TwitchBoard(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            "Panel de Twitch",
            "Qué hace cada tramo de bits y cada recompensa (tus reglas de Twitch), meta de bits, top y últimos canjes.",
            () => o.UrlOf(OverlaysViewModel.KeyTwitchBoard),
            [
                new DesignSection("Distribución",
                [
                    new ChoiceField(nameof(TwitchBoardDesign.Layout), "Bloques",
                        [("En columna", TwitchBoardDesign.LayoutColumn), ("En fila", TwitchBoardDesign.LayoutRow)]),
                    new ColorField(nameof(TwitchBoardDesign.AccentColor), "Color de acento", "Morado de Twitch"),
                ]),
                new DesignSection("Bits y efectos",
                [
                    new ToggleField(nameof(TwitchBoardDesign.ShowMenu), "Enseñar qué hace cada cosa",
                        "Sale de Reglas → Twitch y se ilumina la fila que alguien activa."),
                    new TextField(nameof(TwitchBoardDesign.MenuTitle), "Título", TwitchBoardDesign.DefaultMenuTitle, maxLength: 40)
                        { ShowIf = nameof(TwitchBoardDesign.ShowMenu) },
                    new NumberField(nameof(TwitchBoardDesign.MenuCount), "Filas a la vista", 1, 12, 1) { Integer = true, ShowIf = nameof(TwitchBoardDesign.ShowMenu) },
                    new ToggleField(nameof(TwitchBoardDesign.MenuBits), "Tramos de bits") { ShowIf = nameof(TwitchBoardDesign.ShowMenu) },
                    new ToggleField(nameof(TwitchBoardDesign.MenuRewards), "Recompensas de puntos") { ShowIf = nameof(TwitchBoardDesign.ShowMenu) },
                    new ToggleField(nameof(TwitchBoardDesign.MenuRotate), "Turnar las filas que no caben",
                        "Si hay más tramos o recompensas que filas, se cambian por páginas (como los regalos).")
                        { ShowIf = nameof(TwitchBoardDesign.ShowMenu) },
                    new NumberField(nameof(TwitchBoardDesign.MenuRotateSeconds), "Cada", 2, 60, 1)
                        { Unit = "s", ShowIf = nameof(TwitchBoardDesign.MenuRotate) },
                    new ChoiceField(nameof(TwitchBoardDesign.MenuTransition), "Transición", Transitions)
                        { ShowIf = nameof(TwitchBoardDesign.MenuRotate) },
                    new NumberField(nameof(TwitchBoardDesign.MenuTransitionMs), "Duración de la transición", 150, 2000, 50)
                        { Integer = true, Unit = "ms", ShowIf = nameof(TwitchBoardDesign.MenuRotate) },
                    new ToggleField(nameof(TwitchBoardDesign.MenuShowProgress), "Barra hasta el siguiente cambio")
                        { ShowIf = nameof(TwitchBoardDesign.MenuRotate) },
                    new ToggleField(nameof(TwitchBoardDesign.MenuJumpToHit), "Mostrar al momento la fila que alguien activa")
                        { ShowIf = nameof(TwitchBoardDesign.MenuRotate) },
                ]),
                new DesignSection("Meta de bits",
                [
                    new ToggleField(nameof(TwitchBoardDesign.ShowGoal), "Enseñar la meta"),
                    new TextField(nameof(TwitchBoardDesign.GoalTitle), "Título", TwitchBoardDesign.DefaultGoalTitle, maxLength: 40)
                        { ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                    new IntField(nameof(TwitchBoardDesign.GoalTarget), "Objetivo (bits)", 1, 10_000_000) { ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                    new ToggleField(nameof(TwitchBoardDesign.GoalOverflow), "Seguir contando al pasarla") { ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                    new NumberField(nameof(TwitchBoardDesign.BarThickness), "Grosor de la barra", 3, 24, 1)
                        { Unit = "px", ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                    new ToggleField(nameof(TwitchBoardDesign.BarShine), "Brillo en la barra") { ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                    new ToggleField(nameof(TwitchBoardDesign.TierColors), "Barra con el color del nivel de bits") { ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                    new ChoiceField(nameof(TwitchBoardDesign.Celebrate), "Al completar", Celebrations) { ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                ]),
                new DesignSection("Top de bits",
                [
                    new ToggleField(nameof(TwitchBoardDesign.ShowTop), "Enseñar el top"),
                    new TextField(nameof(TwitchBoardDesign.TopTitle), "Título", TwitchBoardDesign.DefaultTopTitle, maxLength: 40)
                        { ShowIf = nameof(TwitchBoardDesign.ShowTop) },
                    new NumberField(nameof(TwitchBoardDesign.TopCount), "Puestos", 1, 10, 1) { Integer = true, ShowIf = nameof(TwitchBoardDesign.ShowTop) },
                ]),
                new DesignSection("Últimos canjes",
                [
                    new ToggleField(nameof(TwitchBoardDesign.ShowRedeems), "Enseñar los canjes"),
                    new TextField(nameof(TwitchBoardDesign.RedeemTitle), "Título", TwitchBoardDesign.DefaultRedeemTitle, maxLength: 40)
                        { ShowIf = nameof(TwitchBoardDesign.ShowRedeems) },
                    new NumberField(nameof(TwitchBoardDesign.RedeemCount), "Cuántos", 1, 10, 1) { Integer = true, ShowIf = nameof(TwitchBoardDesign.ShowRedeems) },
                    new ToggleField(nameof(TwitchBoardDesign.ShowCost), "Enseñar el coste") { ShowIf = nameof(TwitchBoardDesign.ShowRedeems) },
                ]),
                new DesignSection("Letra y colores",
                [
                    // Un paso por debajo del mínimo es «la general» (0).
                    new NumberField(nameof(TwitchBoardDesign.TitleSize), "Letra de los títulos", 9, 36, 1) { Unit = "px", ZeroText = "La general" },
                    new NumberField(nameof(TwitchBoardDesign.TextSize), "Letra de las filas", 9, 32, 1) { Unit = "px", ZeroText = "La general" },
                    new NumberField(nameof(TwitchBoardDesign.NumberSize), "Número de la meta", 13, 80, 1) { Unit = "px", ZeroText = "Automática" },
                    new ColorField(nameof(TwitchBoardDesign.TitleColor), "Color de los títulos", "El general"),
                    new ColorField(nameof(TwitchBoardDesign.TextColor), "Color de nombres y efectos", "El general"),
                    new ColorField(nameof(TwitchBoardDesign.NumberColor), "Color del número de la meta", "El general"),
                ]),
                new DesignSection("Bloques",
                [
                    new NumberField(nameof(TwitchBoardDesign.BlockWidth), "Ancho", 160, 600, 10) { Unit = "px" },
                    new NumberField(nameof(TwitchBoardDesign.Gap), "Separación", 0, 40, 1) { Unit = "px" },
                    new NumberField(nameof(TwitchBoardDesign.CornerRadius), "Esquinas", 0, 40, 1) { Unit = "px" },
                ]),
                Transparency(),
            ],
            () => o.Current.TwitchBoard,
            d => o.Set(p => p with { TwitchBoard = d }),
            TwitchBoardDesign.Default,
            o.CopyUrl)
        .WithAction("Ver con datos de muestra", o.TestTwitchBoard)
        .WithPreset("Solo efectos", Values((nameof(TwitchBoardDesign.ShowMenu), true), (nameof(TwitchBoardDesign.ShowGoal), false), (nameof(TwitchBoardDesign.ShowTop), false), (nameof(TwitchBoardDesign.ShowRedeems), false)))
        .WithPreset("Completo", Values((nameof(TwitchBoardDesign.ShowMenu), true), (nameof(TwitchBoardDesign.ShowGoal), true), (nameof(TwitchBoardDesign.ShowTop), true), (nameof(TwitchBoardDesign.ShowRedeems), true), (nameof(TwitchBoardDesign.Layout), TwitchBoardDesign.LayoutColumn)))
        .WithPreset("Solo la meta", Values((nameof(TwitchBoardDesign.ShowGoal), true), (nameof(TwitchBoardDesign.ShowTop), false), (nameof(TwitchBoardDesign.ShowRedeems), false)))
        .WithPreset("Barra", Values((nameof(TwitchBoardDesign.ShowGoal), true), (nameof(TwitchBoardDesign.ShowTop), true), (nameof(TwitchBoardDesign.ShowRedeems), false), (nameof(TwitchBoardDesign.Layout), TwitchBoardDesign.LayoutRow)))
        .WithPreset("Ranking", Values((nameof(TwitchBoardDesign.ShowGoal), false), (nameof(TwitchBoardDesign.ShowTop), true), (nameof(TwitchBoardDesign.ShowRedeems), false), (nameof(TwitchBoardDesign.TopCount), 5)));
}
