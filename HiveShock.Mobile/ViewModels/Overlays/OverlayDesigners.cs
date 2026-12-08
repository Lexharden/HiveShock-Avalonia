using System.Text.Json.Nodes;
using HiveShock.Overlays;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels.Overlays;

/// <summary>
/// Qué se puede ajustar de cada overlay en el móvil, agrupado como en el escritorio. Los valores válidos son las
/// constantes de los diseños de Core: lo que se elige aquí se ve igual en la página web y en el escritorio.
/// </summary>
internal static class OverlayDesigners
{
    private static (string, string)[] Transitions =>
    [
        (Loc.T("mobile.designer.fundido"), GiftBoard.TransitionFade), (Loc.T("choice.deslizar"), GiftBoard.TransitionSlide), (Loc.T("choice.zoom"), GiftBoard.TransitionZoom),
        (Loc.T("choice.girar"), GiftBoard.TransitionFlip), (Loc.T("choice.ninguna"), GiftBoard.TransitionNone),
    ];

    private static (string, string)[] Positions =>
    [
        (Loc.T("choice.arriba"), AlertDesign.PositionTop), (Loc.T("choice.centro"), AlertDesign.PositionCenter), (Loc.T("choice.abajo"), AlertDesign.PositionBottom),
    ];

    private static (string, string)[] AlertStyles =>
    [
        (Loc.T("choice.banner"), AlertDesign.StyleBanner), (Loc.T("choice.tarjeta"), AlertDesign.StyleCard), (Loc.T("choice.minima"), AlertDesign.StyleMinimal),
    ];

    private static (string, string)[] Entrances =>
    [
        (Loc.T("choice.caer"), AlertDesign.EnterDrop), (Loc.T("key_macros.saltar"), AlertDesign.EnterPop), (Loc.T("choice.deslizar"), AlertDesign.EnterSlide),
        (Loc.T("mobile.designer.fundido"), AlertDesign.EnterFade),
    ];

    private static (string, string)[] Celebrations =>
    [
        (Loc.T("choice.confeti"), GoalDesign.CelebrateConfetti), (Loc.T("choice.brillo"), GoalDesign.CelebrateGlow), (Loc.T("choice.nada"), GoalDesign.CelebrateNone),
    ];

    /// <summary>Opacidad de todo el overlay y del fondo de sus tarjetas (0 = la del aspecto general).</summary>
    private static DesignSection Transparency() => new(Loc.T("mobile.designer.transparencia"),
    [
        new NumberField(nameof(CounterDesign.Opacity), Loc.T("mobile.designer.opacidad_del_overlay"), OverlayOpacity.Min, 1, 0.05,
            Loc.T("mobile.designer.todo_el_overlay_texto_incluido")) { Percent = true },
        new NumberField(nameof(CounterDesign.BackgroundOpacity), Loc.T("mobile.designer.opacidad_del_fondo"), 0, 1, 0.05,
            Loc.T("mobile.designer.solo_las_tarjetas_al_minimo")) { Percent = true, ZeroText = Loc.T("mobile.designer.la_general") },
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
            Loc.T("mobile.overlays.aspecto_general"),
            Loc.T("mobile.designer.tamano_colores_y_fondo_comunes"),
            () => "",
            [
                new DesignSection(Loc.T("studio.tamano"),
                [
                    new NumberField(nameof(OverlayLookSettings.Scale), Loc.T("mobile.designer.escala"), 1, 3, 0.1, Loc.T("mobile.designer.todo_mas_grande_o_mas")) { Unit = "×" },
                    new NumberField(nameof(OverlayLookSettings.NumberSize), Loc.T("mobile.designer.numero_del_contador"), 28, 140, 2) { Unit = Loc.T("mobile.designer.px") },
                    new NumberField(nameof(OverlayLookSettings.TitleSize), Loc.T("common.titulos"), 10, 36, 1) { Unit = Loc.T("mobile.designer.px") },
                    new NumberField(nameof(OverlayLookSettings.GiftNameSize), Loc.T("mobile.designer.nombres_de_regalos"), 10, 32, 1) { Unit = Loc.T("mobile.designer.px") },
                    new ChoiceField(nameof(OverlayLookSettings.Align), Loc.T("mobile.designer.alineacion"),
                        [(Loc.T("mobile.designer.centrado"), OverlayLookSettings.AlignCenter), (Loc.T("mobile.designer.izquierda"), OverlayLookSettings.AlignLeft)]),
                ]),
                new DesignSection(Loc.T("designer.opacity_editor.fondo"),
                [
                    new ToggleField(nameof(OverlayLookSettings.ShowBackground), Loc.T("mobile.designer.tarjeta_de_fondo"), Loc.T("mobile.designer.apagado_solo_se_ve_el")),
                    new NumberField(nameof(OverlayLookSettings.BackgroundOpacity), Loc.T("mobile.designer.opacidad_del_fondo"), 0.15, 1, 0.05)
                        { Percent = true, ShowIf = nameof(OverlayLookSettings.ShowBackground) },
                    new ColorField(nameof(OverlayLookSettings.BackgroundColor), Loc.T("mobile.designer.color_del_fondo"), Loc.T("mobile.designer.azul_noche"))
                        { ShowIf = nameof(OverlayLookSettings.ShowBackground) },
                ]),
                new DesignSection(Loc.T("mobile.designer.colores_del_texto"),
                [
                    new ColorField(nameof(OverlayLookSettings.NumberColor), Loc.T("mobile.designer.numeros"), Loc.T("color.white")),
                    new ColorField(nameof(OverlayLookSettings.TitleColor), Loc.T("common.titulos"), Loc.T("mobile.designer.gris_claro")),
                    new ColorField(nameof(OverlayLookSettings.GiftColor), Loc.T("mobile.designer.nombres_de_regalos"), Loc.T("color.white")),
                ]),
                new DesignSection(Loc.T("common.titulos"),
                [
                    new TextField(nameof(OverlayLookSettings.CounterTitle), Loc.T("studio.titulo_del_contador"), Loc.T("mobile.designer.muertes_o_vidas_segun_el"), maxLength: 40),
                    new ToggleField(nameof(OverlayLookSettings.ShowGiftsTitle), Loc.T("mobile.designer.titulo_en_el_panel_de")),
                    new TextField(nameof(OverlayLookSettings.GiftsTitle), Loc.T("mobile.designer.texto_del_titulo"), Loc.T("common.regalos"), maxLength: 40)
                        { ShowIf = nameof(OverlayLookSettings.ShowGiftsTitle) },
                ]),
            ],
            () => o.Current.Look,
            look => o.Set(p => p with { Look = look }),
            OverlayLookSettings.Default,
            o.CopyUrl)
        .WithPreset(Loc.T("mobile.designer.sin_fondo"), Values((nameof(OverlayLookSettings.ShowBackground), false)))
        .WithPreset(Loc.T("mobile.designer.cristal"), Values((nameof(OverlayLookSettings.ShowBackground), true), (nameof(OverlayLookSettings.BackgroundOpacity), 0.55)))
        .WithPreset(Loc.T("mobile.designer.solido"), Values((nameof(OverlayLookSettings.ShowBackground), true), (nameof(OverlayLookSettings.BackgroundOpacity), 1.0)))
        .WithPreset(Loc.T("mobile.designer.grande"), Values((nameof(OverlayLookSettings.Scale), 2.0)));

    // ------------------------------------------------------------------ alertas

    public static OverlayDesignerViewModel Alerts(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            Loc.T("studio.alertas"),
            Loc.T("mobile.designer.avisos_de_regalos_y_seguidores"),
            () => o.UrlOf(OverlaysViewModel.KeyAlerts),
            [
                new DesignSection(Loc.T("common.estilo"),
                [
                    new ChoiceField(nameof(AlertDesign.Style), Loc.T("common.estilo"), AlertStyles),
                    new ChoiceField(nameof(AlertDesign.Position), Loc.T("common.posicion"), Positions),
                    new ChoiceField(nameof(AlertDesign.Enter), Loc.T("common.entrada"), Entrances),
                    new NumberField(nameof(AlertDesign.DurationSeconds), Loc.T("common.duracion"), 2, 30, 1) { Unit = Loc.T("common.s") },
                    new NumberField(nameof(AlertDesign.ImageSize), Loc.T("mobile.designer.tamano_de_la_imagen"), 40, 220, 4) { Unit = Loc.T("mobile.designer.px") },
                    new ColorField(nameof(AlertDesign.AccentColor), Loc.T("mobile.designer.color_de_acento"), Loc.T("mobile.designer.el_del_tema")),
                ]),
                new DesignSection(Loc.T("mobile.designer.que_se_avisa"),
                [
                    new ToggleField(nameof(AlertDesign.ShowGifts), Loc.T("common.regalos")),
                    new IntField(nameof(AlertDesign.MinDiamonds), Loc.T("mobile.designer.solo_regalos_desde_diamantes"), 0, 1_000_000,
                        Loc.T("designer.twitch.0_todos")) { ShowIf = nameof(AlertDesign.ShowGifts) },
                    new IntField(nameof(AlertDesign.BigDiamonds), Loc.T("mobile.designer.regalo_grande_desde_diamantes"), 0, 1_000_000,
                        Loc.T("mobile.designer.sale_mas_grande_y_con")) { ShowIf = nameof(AlertDesign.ShowGifts) },
                    new ToggleField(nameof(AlertDesign.ShowFollows), Loc.T("designer.alert.seguidores_nuevos")),
                ]),
                new DesignSection(Loc.T("mobile.designer.textos"),
                [
                    new TextField(nameof(AlertDesign.GiftText), Loc.T("designer.alert.regalo"), AlertDesign.DefaultGiftText,
                        Loc.T("mobile.designer.gift_es_el_nombre_del")),
                    new TextField(nameof(AlertDesign.FollowText), Loc.T("designer.alert.seguidor"), AlertDesign.DefaultFollowText),
                ]),
                new DesignSection(Loc.T("mobile.designer.sonido"),
                [
                    new ToggleField(nameof(AlertDesign.Sound), Loc.T("mobile.designer.aviso_sonoro"), Loc.T("mobile.designer.suena_en_obs_activale_el")),
                    new NumberField(nameof(AlertDesign.Volume), Loc.T("common.volumen"), 0.05, 1, 0.05) { Percent = true, ShowIf = nameof(AlertDesign.Sound) },
                ]),
                Transparency(),
            ],
            () => o.Current.Alerts,
            d => o.Set(p => p with { Alerts = d }),
            AlertDesign.Default,
            o.CopyUrl)
        .WithAction(Loc.T("designer.alert.regalo"), () => o.TestGiftAlert(big: false))
        .WithAction(Loc.T("designer.alert.regalo_grande"), () => o.TestGiftAlert(big: true))
        .WithAction(Loc.T("designer.alert.seguidor"), o.TestFollowAlert)
        .WithPreset(Loc.T("choice.banner"), Values((nameof(AlertDesign.Style), AlertDesign.StyleBanner), (nameof(AlertDesign.Position), AlertDesign.PositionTop), (nameof(AlertDesign.Enter), AlertDesign.EnterDrop)))
        .WithPreset(Loc.T("choice.centro"), Values((nameof(AlertDesign.Style), AlertDesign.StyleCard), (nameof(AlertDesign.Position), AlertDesign.PositionCenter), (nameof(AlertDesign.Enter), AlertDesign.EnterPop)))
        .WithPreset(Loc.T("common.discreta"), Values((nameof(AlertDesign.Style), AlertDesign.StyleMinimal), (nameof(AlertDesign.Position), AlertDesign.PositionBottom), (nameof(AlertDesign.Enter), AlertDesign.EnterFade)));

    // ------------------------------------------------------------------ panel de regalos

    public static OverlayDesignerViewModel Gifts(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            Loc.T("mobile.designer.panel_de_regalos"),
            Loc.T("mobile.designer.los_regalos_marcados_en_el"),
            () => o.UrlOf(OverlaysViewModel.KeyGifts),
            [
                new DesignSection(Loc.T("mobile.designer.distribucion"),
                [
                    new ChoiceField(nameof(GiftBoardSettings.CardStyle), Loc.T("mobile.designer.tarjetas"),
                        [(Loc.T("mobile.designer.mosaico"), HiveShock.Overlays.GiftBoard.StyleTile), (Loc.T("designer.gift_board.fila"), HiveShock.Overlays.GiftBoard.StyleRow), (Loc.T("designer.gift_board.solo_icono"), HiveShock.Overlays.GiftBoard.StyleIcon)]),
                    new NumberField(nameof(GiftBoardSettings.Columns), Loc.T("common.columnas"), 1, 8, 1) { Integer = true },
                    new NumberField(nameof(GiftBoardSettings.Rows), Loc.T("designer.twitch.filas"), 1, 6, 1) { Integer = true },
                    new NumberField(nameof(GiftBoardSettings.ImageSize), Loc.T("mobile.designer.tamano_de_la_imagen"), 24, 160, 4) { Unit = Loc.T("mobile.designer.px") },
                    new NumberField(nameof(GiftBoardSettings.Gap), Loc.T("common.separacion"), 0, 40, 1) { Unit = Loc.T("mobile.designer.px") },
                    new NumberField(nameof(GiftBoardSettings.CornerRadius), Loc.T("mobile.designer.esquinas_redondeadas"), 0, 40, 1) { Unit = Loc.T("mobile.designer.px") },
                    new ChoiceField(nameof(GiftBoardSettings.Sort), Loc.T("designer.gift_board.orden"),
                        [(Loc.T("mobile.designer.el_de_la_lista"), HiveShock.Overlays.GiftBoard.SortManual), (Loc.T("mobile.designer.baratos_primero"), HiveShock.Overlays.GiftBoard.SortCheap),
                         (Loc.T("mobile.designer.caros_primero"), HiveShock.Overlays.GiftBoard.SortExpensive), (Loc.T("mobile.designer.por_nombre"), HiveShock.Overlays.GiftBoard.SortName)]),
                    new ToggleField(nameof(GiftBoardSettings.ShowNames), Loc.T("mobile.designer.nombres")),
                    new ToggleField(nameof(GiftBoardSettings.ShowDiamonds), Loc.T("gifts.diamantes")),
                    new ColorField(nameof(GiftBoardSettings.AccentColor), Loc.T("mobile.designer.color_de_acento"), Loc.T("mobile.designer.el_del_tema")),
                ]),
                new DesignSection(Loc.T("mobile.designer.rotacion"),
                [
                    new ToggleField(nameof(GiftBoardSettings.Rotate), Loc.T("mobile.designer.rotar_si_no_caben")),
                    new ChoiceField(nameof(GiftBoardSettings.RotateMode), Loc.T("mobile.designer.como_rota"),
                        [(Loc.T("designer.gift_board.pagina_entera"), HiveShock.Overlays.GiftBoard.RotatePage), (Loc.T("mobile.designer.uno_a_uno"), HiveShock.Overlays.GiftBoard.RotateSlot)])
                        { ShowIf = nameof(GiftBoardSettings.Rotate) },
                    new NumberField(nameof(GiftBoardSettings.RotateSeconds), Loc.T("common.cada"), 2, 60, 1) { Unit = Loc.T("common.s"), ShowIf = nameof(GiftBoardSettings.Rotate) },
                    new ChoiceField(nameof(GiftBoardSettings.Transition), Loc.T("common.transicion"), Transitions) { ShowIf = nameof(GiftBoardSettings.Rotate) },
                    new NumberField(nameof(GiftBoardSettings.TransitionMs), Loc.T("mobile.designer.duracion_de_la_transicion"), 150, 2000, 50)
                        { Integer = true, Unit = Loc.T("key_macros.ms"), ShowIf = nameof(GiftBoardSettings.Rotate) },
                    new ToggleField(nameof(GiftBoardSettings.Stagger), Loc.T("mobile.designer.escalonada"), Loc.T("mobile.designer.las_tarjetas_entran_una_tras")),
                ]),
                new DesignSection(Loc.T("mobile.designer.animacion"),
                [
                    new ToggleField(nameof(GiftBoardSettings.IdleFloat), Loc.T("mobile.designer.flotar_en_reposo")),
                    new ChoiceField(nameof(GiftBoardSettings.HitEffect), Loc.T("mobile.designer.al_recibir_un_regalo"),
                        [(Loc.T("choice.latido"), HiveShock.Overlays.GiftBoard.HitPulse), (Loc.T("choice.brillo"), HiveShock.Overlays.GiftBoard.HitGlow),
                         (Loc.T("mobile.designer.temblor"), HiveShock.Overlays.GiftBoard.HitShake), (Loc.T("choice.nada"), HiveShock.Overlays.GiftBoard.HitNone)]),
                    new ToggleField(nameof(GiftBoardSettings.JumpToHit), Loc.T("mobile.designer.saltar_a_su_pagina"), Loc.T("mobile.designer.si_el_regalo_no_esta")),
                    new ToggleField(nameof(GiftBoardSettings.ShowProgress), Loc.T("mobile.designer.barra_de_la_rotacion")),
                ]),
                Transparency(),
            ],
            () => o.Current.GiftBoard,
            d => o.Set(p => p with { GiftBoard = d }),
            GiftBoardSettings.Default,
            o.CopyUrl)
        .WithAction(Loc.T("mobile.designer.resaltar_un_regalo"), o.TestHighlight)
        .WithPreset(Loc.T("mobile.designer.mosaico_3_2"), Values((nameof(GiftBoardSettings.CardStyle), HiveShock.Overlays.GiftBoard.StyleTile), (nameof(GiftBoardSettings.Columns), 3), (nameof(GiftBoardSettings.Rows), 2)))
        .WithPreset(Loc.T("mobile.designer.lista"), Values((nameof(GiftBoardSettings.CardStyle), HiveShock.Overlays.GiftBoard.StyleRow), (nameof(GiftBoardSettings.Columns), 1), (nameof(GiftBoardSettings.Rows), 5)))
        .WithPreset(Loc.T("mobile.designer.tira_de_iconos"), Values((nameof(GiftBoardSettings.CardStyle), HiveShock.Overlays.GiftBoard.StyleIcon), (nameof(GiftBoardSettings.Columns), 6), (nameof(GiftBoardSettings.Rows), 1)));

    // ------------------------------------------------------------------ metas

    public static OverlayDesignerViewModel Goals(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            Loc.T("common.metas"),
            Loc.T("mobile.designer.progreso_de_las_metas_de"),
            () => o.UrlOf(OverlaysViewModel.KeyGoals),
            [
                new DesignSection(Loc.T("common.estilo"),
                [
                    new ChoiceField(nameof(GoalDesign.Style), Loc.T("common.estilo"),
                        [(Loc.T("choice.tarjeta"), GoalDesign.StyleCard), (Loc.T("choice.barra"), GoalDesign.StyleBar), (Loc.T("choice.anillo"), GoalDesign.StyleRing)]),
                    new NumberField(nameof(GoalDesign.Columns), Loc.T("common.columnas"), 1, 4, 1) { Integer = true },
                    new NumberField(nameof(GoalDesign.MaxVisible), Loc.T("mobile.designer.metas_a_la_vista"), 1, 8, 1) { Integer = true },
                    new NumberField(nameof(GoalDesign.BarThickness), Loc.T("mobile.designer.grosor_de_la_barra"), 3, 24, 1) { Unit = Loc.T("mobile.designer.px") },
                    new ToggleField(nameof(GoalDesign.BarShine), Loc.T("mobile.designer.brillo_en_la_barra")),
                    new ColorField(nameof(GoalDesign.AccentColor), Loc.T("mobile.designer.color_de_la_barra"), Loc.T("mobile.designer.el_del_tema")),
                ]),
                new DesignSection(Loc.T("mobile.designer.que_se_ve"),
                [
                    new ToggleField(nameof(GoalDesign.ShowIcons), Loc.T("mobile.designer.imagenes_de_los_regalos")),
                    new ToggleField(nameof(GoalDesign.ShowCount), Loc.T("mobile.designer.cuenta_3_10")),
                    new ToggleField(nameof(GoalDesign.ShowPercent), Loc.T("mobile.designer.porcentaje")),
                    new ToggleField(nameof(GoalDesign.HideCompleted), Loc.T("mobile.designer.ocultar_las_completadas")),
                    new ChoiceField(nameof(GoalDesign.Celebrate), Loc.T("mobile.designer.al_completar"), Celebrations),
                ]),
                new DesignSection(Loc.T("mobile.designer.rotacion"),
                [
                    new ToggleField(nameof(GoalDesign.Rotate), Loc.T("mobile.designer.rotar_si_no_caben")),
                    new NumberField(nameof(GoalDesign.RotateSeconds), Loc.T("common.cada"), 2, 60, 1) { Unit = Loc.T("common.s"), ShowIf = nameof(GoalDesign.Rotate) },
                    new ChoiceField(nameof(GoalDesign.Transition), Loc.T("common.transicion"), Transitions) { ShowIf = nameof(GoalDesign.Rotate) },
                    new NumberField(nameof(GoalDesign.TransitionMs), Loc.T("mobile.designer.duracion_de_la_transicion"), 150, 2000, 50)
                        { Integer = true, Unit = Loc.T("key_macros.ms"), ShowIf = nameof(GoalDesign.Rotate) },
                ]),
                Transparency(),
            ],
            () => o.Current.Goals,
            d => o.Set(p => p with { Goals = d }),
            GoalDesign.Default,
            o.CopyUrl)
        .WithPreset(Loc.T("mobile.designer.tarjetas"), Values((nameof(GoalDesign.Style), GoalDesign.StyleCard), (nameof(GoalDesign.Columns), 1)))
        .WithPreset(Loc.T("mobile.designer.barras_finas"), Values((nameof(GoalDesign.Style), GoalDesign.StyleBar), (nameof(GoalDesign.BarThickness), 6.0)))
        .WithPreset(Loc.T("designer.goal.anillos"), Values((nameof(GoalDesign.Style), GoalDesign.StyleRing), (nameof(GoalDesign.Columns), 3)));

    // ------------------------------------------------------------------ contador

    public static OverlayDesignerViewModel Counter(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            Loc.T("studio.contador"),
            Loc.T("mobile.designer.muertes_o_vidas_del_juego"),
            () => o.UrlOf(OverlaysViewModel.KeyCounter),
            [
                new DesignSection(Loc.T("common.estilo"),
                [
                    new ChoiceField(nameof(CounterDesign.Style), Loc.T("common.estilo"),
                        [(Loc.T("choice.tarjeta"), CounterDesign.StyleCard), (Loc.T("mobile.designer.insignia"), CounterDesign.StyleBadge), (Loc.T("mobile.designer.minimo"), CounterDesign.StyleMinimal)]),
                    new ChoiceField(nameof(CounterDesign.Icon), Loc.T("designer.counter.icono"),
                        [(Loc.T("choice.automatico"), CounterDesign.IconAuto), (Loc.T("choice.corazon"), CounterDesign.IconHeart), (Loc.T("choice.calavera"), CounterDesign.IconSkull),
                         (Loc.T("choice.estrella"), CounterDesign.IconStar), (Loc.T("choice.ninguno"), CounterDesign.IconNone)]),
                    new ChoiceField(nameof(CounterDesign.TitlePosition), Loc.T("common.titulo"),
                        [(Loc.T("choice.arriba"), CounterDesign.TitleTop), (Loc.T("choice.abajo"), CounterDesign.TitleBottom), (Loc.T("choice.oculto"), CounterDesign.TitleHidden)]),
                    new ColorField(nameof(CounterDesign.AccentColor), Loc.T("mobile.designer.color_de_acento"), Loc.T("mobile.designer.el_del_tema")),
                ]),
                new DesignSection(Loc.T("mobile.designer.al_cambiar"),
                [
                    new ChoiceField(nameof(CounterDesign.ChangeAnimation), Loc.T("mobile.designer.animacion"),
                        [(Loc.T("key_macros.saltar"), CounterDesign.ChangePop), (Loc.T("choice.rebotar"), CounterDesign.ChangeBounce), (Loc.T("choice.rodar"), CounterDesign.ChangeRoll), (Loc.T("choice.ninguna"), CounterDesign.ChangeNone)]),
                    new ToggleField(nameof(CounterDesign.FlashOnChange), Loc.T("mobile.designer.destello")),
                    new ToggleField(nameof(CounterDesign.ShowDelta), Loc.T("mobile.designer.ensenar_1_1")),
                    new IntField(nameof(CounterDesign.WarnAt), Loc.T("mobile.designer.aviso_en_rojo_con_vidas"), 0, 100_000,
                        Loc.T("mobile.designer.con_vidas_el_numero_se")),
                ]),
                Transparency(),
            ],
            () => o.Current.Counter,
            d => o.Set(p => p with { Counter = d }),
            CounterDesign.Default,
            o.CopyUrl)
        .WithAction(Loc.T("mobile.designer.sumar_1"), () => o.TestCounter(1))
        .WithAction(Loc.T("mobile.designer.restar_1"), () => o.TestCounter(-1))
        .WithPreset(Loc.T("choice.tarjeta"), Values((nameof(CounterDesign.Style), CounterDesign.StyleCard), (nameof(CounterDesign.TitlePosition), CounterDesign.TitleTop)))
        .WithPreset(Loc.T("mobile.designer.insignia"), Values((nameof(CounterDesign.Style), CounterDesign.StyleBadge), (nameof(CounterDesign.TitlePosition), CounterDesign.TitleHidden)))
        .WithPreset(Loc.T("choice.solo_numero"), Values((nameof(CounterDesign.Style), CounterDesign.StyleMinimal), (nameof(CounterDesign.Icon), CounterDesign.IconNone)));

    // ------------------------------------------------------------------ Twitch

    public static OverlayDesignerViewModel TwitchAlerts(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            Loc.T("mobile.designer.alertas_de_twitch"),
            Loc.T("mobile.designer.bits_y_canjes_de_puntos"),
            () => o.UrlOf(OverlaysViewModel.KeyTwitch),
            [
                new DesignSection(Loc.T("common.estilo"),
                [
                    new ChoiceField(nameof(TwitchAlertDesign.Style), Loc.T("common.estilo"), AlertStyles),
                    new ChoiceField(nameof(TwitchAlertDesign.Position), Loc.T("common.posicion"), Positions),
                    new ChoiceField(nameof(TwitchAlertDesign.Enter), Loc.T("common.entrada"), Entrances),
                    new NumberField(nameof(TwitchAlertDesign.DurationSeconds), Loc.T("common.duracion"), 2, 30, 1) { Unit = Loc.T("common.s") },
                    new NumberField(nameof(TwitchAlertDesign.IconSize), Loc.T("mobile.designer.tamano_del_icono"), 40, 220, 4) { Unit = Loc.T("mobile.designer.px") },
                ]),
                new DesignSection(Loc.T("twitch.bits"),
                [
                    new ToggleField(nameof(TwitchAlertDesign.ShowBits), Loc.T("designer.twitch.avisar_de_los_bits")),
                    new IntField(nameof(TwitchAlertDesign.MinBits), Loc.T("mobile.designer.solo_desde_bits"), 0, 1_000_000, Loc.T("designer.twitch.0_todos"))
                        { ShowIf = nameof(TwitchAlertDesign.ShowBits) },
                    new IntField(nameof(TwitchAlertDesign.BigBits), Loc.T("mobile.designer.grande_desde_bits"), 0, 1_000_000, Loc.T("mobile.designer.mas_grande_y_con_confeti"))
                        { ShowIf = nameof(TwitchAlertDesign.ShowBits) },
                    new TextField(nameof(TwitchAlertDesign.BitsText), Loc.T("value_kind.text"), TwitchAlertDesign.DefaultBitsText, Loc.T("mobile.designer.bits_es_la_cantidad"))
                        { ShowIf = nameof(TwitchAlertDesign.ShowBits) },
                    new ToggleField(nameof(TwitchAlertDesign.TierColors), Loc.T("mobile.designer.color_segun_el_nivel")) { ShowIf = nameof(TwitchAlertDesign.ShowBits) },
                    new ColorField(nameof(TwitchAlertDesign.BitsColor), Loc.T("mobile.designer.color_fijo_de_los_bits"), Loc.T("mobile.designer.morado_de_twitch"),
                        Loc.T("mobile.designer.se_usa_con_color_segun")) { ShowIf = nameof(TwitchAlertDesign.ShowBits) },
                ]),
                new DesignSection(Loc.T("mobile.designer.puntos_del_canal"),
                [
                    new ToggleField(nameof(TwitchAlertDesign.ShowRedemptions), Loc.T("mobile.designer.avisar_de_los_canjes")),
                    new IntField(nameof(TwitchAlertDesign.MinCost), Loc.T("mobile.designer.solo_desde_puntos"), 0, 10_000_000, Loc.T("designer.twitch.0_todos"))
                        { ShowIf = nameof(TwitchAlertDesign.ShowRedemptions) },
                    new TextField(nameof(TwitchAlertDesign.RedeemText), Loc.T("value_kind.text"), TwitchAlertDesign.DefaultRedeemText, Loc.T("mobile.designer.reward_es_la_recompensa"))
                        { ShowIf = nameof(TwitchAlertDesign.ShowRedemptions) },
                    new ToggleField(nameof(TwitchAlertDesign.ShowCost), Loc.T("mobile.designer.ensenar_el_coste")) { ShowIf = nameof(TwitchAlertDesign.ShowRedemptions) },
                    new ColorField(nameof(TwitchAlertDesign.RedeemColor), Loc.T("designer.twitch.color_de_los_canjes"), Loc.T("mobile.designer.morado_de_twitch"))
                        { ShowIf = nameof(TwitchAlertDesign.ShowRedemptions) },
                ]),
                new DesignSection(Loc.T("mobile.designer.efecto_en_el_juego"),
                [
                    new ToggleField(nameof(TwitchAlertDesign.ShowEffect), Loc.T("mobile.designer.ensenar_que_efecto_lanza"),
                        Loc.T("mobile.designer.segun_reglas_twitch_el_tramo")),
                    new TextField(nameof(TwitchAlertDesign.EffectText), Loc.T("value_kind.text"), TwitchAlertDesign.DefaultEffectText, Loc.T("mobile.designer.effect_es_el_efecto"))
                        { ShowIf = nameof(TwitchAlertDesign.ShowEffect) },
                ]),
                new DesignSection(Loc.T("mobile.designer.mensaje_y_sonido"),
                [
                    new ToggleField(nameof(TwitchAlertDesign.ShowMessage), Loc.T("mobile.designer.mensaje_del_espectador"), Loc.T("mobile.designer.sin_los_cheermotes_cheer100")),
                    new ToggleField(nameof(TwitchAlertDesign.Sound), Loc.T("mobile.designer.aviso_sonoro"), Loc.T("mobile.designer.suena_en_obs_activale_el")),
                    new NumberField(nameof(TwitchAlertDesign.Volume), Loc.T("common.volumen"), 0.05, 1, 0.05) { Percent = true, ShowIf = nameof(TwitchAlertDesign.Sound) },
                ]),
                Transparency(),
            ],
            () => o.Current.TwitchAlerts,
            d => o.Set(p => p with { TwitchAlerts = d }),
            TwitchAlertDesign.Default,
            o.CopyUrl)
        .WithAction(Loc.T("designer.twitch.100_bits"), () => o.TestTwitch(TwitchOverlayKinds.Bits, 100))
        .WithAction(Loc.T("mobile.designer.5000_bits"), () => o.TestTwitch(TwitchOverlayKinds.Bits, 5000))
        .WithAction(Loc.T("designer.twitch.canje"), () => o.TestTwitch(TwitchOverlayKinds.Redeem, 500))
        .WithPreset(Loc.T("designer.twitch.gemas"), Values((nameof(TwitchAlertDesign.Style), AlertDesign.StyleCard), (nameof(TwitchAlertDesign.TierColors), true), (nameof(TwitchAlertDesign.Enter), AlertDesign.EnterPop)))
        .WithPreset(Loc.T("mobile.designer.impacto"), Values((nameof(TwitchAlertDesign.Style), AlertDesign.StyleCard), (nameof(TwitchAlertDesign.Position), AlertDesign.PositionCenter), (nameof(TwitchAlertDesign.IconSize), 140.0), (nameof(TwitchAlertDesign.Enter), AlertDesign.EnterDrop)))
        .WithPreset(Loc.T("common.discreta"), Values((nameof(TwitchAlertDesign.Style), AlertDesign.StyleMinimal), (nameof(TwitchAlertDesign.Position), AlertDesign.PositionBottom), (nameof(TwitchAlertDesign.Enter), AlertDesign.EnterFade)))
        .WithPreset(Loc.T("color.purple"), Values((nameof(TwitchAlertDesign.TierColors), false), (nameof(TwitchAlertDesign.BitsColor), TwitchAlertDesign.TwitchPurple), (nameof(TwitchAlertDesign.RedeemColor), TwitchAlertDesign.TwitchPurple)));

    public static OverlayDesignerViewModel TwitchBoard(OverlaysViewModel o) => OverlayDesignerViewModel.Create(
            Loc.T("mobile.designer.panel_de_twitch"),
            Loc.T("mobile.designer.que_hace_cada_tramo_de"),
            () => o.UrlOf(OverlaysViewModel.KeyTwitchBoard),
            [
                new DesignSection(Loc.T("mobile.designer.distribucion"),
                [
                    new ChoiceField(nameof(TwitchBoardDesign.Layout), Loc.T("mobile.designer.bloques"),
                        [(Loc.T("choice.en_columna"), TwitchBoardDesign.LayoutColumn), (Loc.T("choice.en_fila"), TwitchBoardDesign.LayoutRow)]),
                    new ColorField(nameof(TwitchBoardDesign.AccentColor), Loc.T("mobile.designer.color_de_acento"), Loc.T("mobile.designer.morado_de_twitch")),
                ]),
                new DesignSection(Loc.T("designer.twitch.bits_y_efectos_2"),
                [
                    new ToggleField(nameof(TwitchBoardDesign.ShowMenu), Loc.T("mobile.designer.ensenar_que_hace_cada_cosa"),
                        Loc.T("mobile.designer.sale_de_reglas_twitch_y")),
                    new TextField(nameof(TwitchBoardDesign.MenuTitle), Loc.T("common.titulo"), TwitchBoardDesign.DefaultMenuTitle, maxLength: 40)
                        { ShowIf = nameof(TwitchBoardDesign.ShowMenu) },
                    new NumberField(nameof(TwitchBoardDesign.MenuCount), Loc.T("common.filas_a_la_vista"), 1, 12, 1) { Integer = true, ShowIf = nameof(TwitchBoardDesign.ShowMenu) },
                    new ToggleField(nameof(TwitchBoardDesign.MenuBits), Loc.T("designer.twitch.tramos_de_bits")) { ShowIf = nameof(TwitchBoardDesign.ShowMenu) },
                    new ToggleField(nameof(TwitchBoardDesign.MenuRewards), Loc.T("mobile.designer.recompensas_de_puntos")) { ShowIf = nameof(TwitchBoardDesign.ShowMenu) },
                    new ToggleField(nameof(TwitchBoardDesign.MenuRotate), Loc.T("designer.twitch.turnar_las_filas_que_no"),
                        Loc.T("mobile.designer.si_hay_mas_tramos_o"))
                        { ShowIf = nameof(TwitchBoardDesign.ShowMenu) },
                    new NumberField(nameof(TwitchBoardDesign.MenuRotateSeconds), Loc.T("common.cada"), 2, 60, 1)
                        { Unit = Loc.T("common.s"), ShowIf = nameof(TwitchBoardDesign.MenuRotate) },
                    new ChoiceField(nameof(TwitchBoardDesign.MenuTransition), Loc.T("common.transicion"), Transitions)
                        { ShowIf = nameof(TwitchBoardDesign.MenuRotate) },
                    new NumberField(nameof(TwitchBoardDesign.MenuTransitionMs), Loc.T("mobile.designer.duracion_de_la_transicion"), 150, 2000, 50)
                        { Integer = true, Unit = Loc.T("key_macros.ms"), ShowIf = nameof(TwitchBoardDesign.MenuRotate) },
                    new ToggleField(nameof(TwitchBoardDesign.MenuShowProgress), Loc.T("mobile.designer.barra_hasta_el_siguiente_cambio"))
                        { ShowIf = nameof(TwitchBoardDesign.MenuRotate) },
                    new ToggleField(nameof(TwitchBoardDesign.MenuJumpToHit), Loc.T("mobile.designer.mostrar_al_momento_la_fila"))
                        { ShowIf = nameof(TwitchBoardDesign.MenuRotate) },
                ]),
                new DesignSection(Loc.T("designer.twitch.meta_de_bits_2"),
                [
                    new ToggleField(nameof(TwitchBoardDesign.ShowGoal), Loc.T("mobile.designer.ensenar_la_meta")),
                    new TextField(nameof(TwitchBoardDesign.GoalTitle), Loc.T("common.titulo"), TwitchBoardDesign.DefaultGoalTitle, maxLength: 40)
                        { ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                    new IntField(nameof(TwitchBoardDesign.GoalTarget), Loc.T("mobile.designer.objetivo_bits"), 1, 10_000_000) { ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                    new ToggleField(nameof(TwitchBoardDesign.GoalOverflow), Loc.T("mobile.designer.seguir_contando_al_pasarla")) { ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                    new NumberField(nameof(TwitchBoardDesign.BarThickness), Loc.T("mobile.designer.grosor_de_la_barra"), 3, 24, 1)
                        { Unit = Loc.T("mobile.designer.px"), ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                    new ToggleField(nameof(TwitchBoardDesign.BarShine), Loc.T("mobile.designer.brillo_en_la_barra")) { ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                    new ToggleField(nameof(TwitchBoardDesign.TierColors), Loc.T("mobile.designer.barra_con_el_color_del")) { ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                    new ChoiceField(nameof(TwitchBoardDesign.Celebrate), Loc.T("mobile.designer.al_completar"), Celebrations) { ShowIf = nameof(TwitchBoardDesign.ShowGoal) },
                ]),
                new DesignSection(Loc.T("mobile.designer.top_de_bits"),
                [
                    new ToggleField(nameof(TwitchBoardDesign.ShowTop), Loc.T("mobile.designer.ensenar_el_top")),
                    new TextField(nameof(TwitchBoardDesign.TopTitle), Loc.T("common.titulo"), TwitchBoardDesign.DefaultTopTitle, maxLength: 40)
                        { ShowIf = nameof(TwitchBoardDesign.ShowTop) },
                    new NumberField(nameof(TwitchBoardDesign.TopCount), Loc.T("designer.twitch.puestos"), 1, 10, 1) { Integer = true, ShowIf = nameof(TwitchBoardDesign.ShowTop) },
                ]),
                new DesignSection(Loc.T("designer.twitch.ultimos_canjes_2"),
                [
                    new ToggleField(nameof(TwitchBoardDesign.ShowRedeems), Loc.T("mobile.designer.ensenar_los_canjes")),
                    new TextField(nameof(TwitchBoardDesign.RedeemTitle), Loc.T("common.titulo"), TwitchBoardDesign.DefaultRedeemTitle, maxLength: 40)
                        { ShowIf = nameof(TwitchBoardDesign.ShowRedeems) },
                    new NumberField(nameof(TwitchBoardDesign.RedeemCount), Loc.T("mobile.designer.cuantos"), 1, 10, 1) { Integer = true, ShowIf = nameof(TwitchBoardDesign.ShowRedeems) },
                    new ToggleField(nameof(TwitchBoardDesign.ShowCost), Loc.T("mobile.designer.ensenar_el_coste")) { ShowIf = nameof(TwitchBoardDesign.ShowRedeems) },
                ]),
                new DesignSection(Loc.T("mobile.designer.letra_y_colores"),
                [
                    // Un paso por debajo del mínimo es «la general» (0).
                    new NumberField(nameof(TwitchBoardDesign.TitleSize), Loc.T("mobile.designer.letra_de_los_titulos"), 9, 36, 1) { Unit = Loc.T("mobile.designer.px"), ZeroText = Loc.T("mobile.designer.la_general") },
                    new NumberField(nameof(TwitchBoardDesign.TextSize), Loc.T("mobile.designer.letra_de_las_filas"), 9, 32, 1) { Unit = Loc.T("mobile.designer.px"), ZeroText = Loc.T("mobile.designer.la_general") },
                    new NumberField(nameof(TwitchBoardDesign.NumberSize), Loc.T("mobile.designer.numero_de_la_meta"), 13, 80, 1) { Unit = Loc.T("mobile.designer.px"), ZeroText = Loc.T("mobile.designer.automatica") },
                    new ColorField(nameof(TwitchBoardDesign.TitleColor), Loc.T("designer.twitch.color_de_los_titulos"), Loc.T("mobile.designer.el_general")),
                    new ColorField(nameof(TwitchBoardDesign.TextColor), Loc.T("designer.twitch.color_de_nombres_y_efectos"), Loc.T("mobile.designer.el_general")),
                    new ColorField(nameof(TwitchBoardDesign.NumberColor), Loc.T("designer.twitch.color_del_numero_de_la"), Loc.T("mobile.designer.el_general")),
                ]),
                new DesignSection(Loc.T("mobile.designer.bloques"),
                [
                    new NumberField(nameof(TwitchBoardDesign.BlockWidth), Loc.T("designer.twitch.ancho"), 160, 600, 10) { Unit = Loc.T("mobile.designer.px") },
                    new NumberField(nameof(TwitchBoardDesign.Gap), Loc.T("common.separacion"), 0, 40, 1) { Unit = Loc.T("mobile.designer.px") },
                    new NumberField(nameof(TwitchBoardDesign.CornerRadius), Loc.T("common.esquinas"), 0, 40, 1) { Unit = Loc.T("mobile.designer.px") },
                ]),
                Transparency(),
            ],
            () => o.Current.TwitchBoard,
            d => o.Set(p => p with { TwitchBoard = d }),
            TwitchBoardDesign.Default,
            o.CopyUrl)
        .WithAction(Loc.T("mobile.designer.ver_con_datos_de_muestra"), o.TestTwitchBoard)
        .WithPreset(Loc.T("mobile.designer.solo_efectos"), Values((nameof(TwitchBoardDesign.ShowMenu), true), (nameof(TwitchBoardDesign.ShowGoal), false), (nameof(TwitchBoardDesign.ShowTop), false), (nameof(TwitchBoardDesign.ShowRedeems), false)))
        .WithPreset(Loc.T("designer.twitch.completo"), Values((nameof(TwitchBoardDesign.ShowMenu), true), (nameof(TwitchBoardDesign.ShowGoal), true), (nameof(TwitchBoardDesign.ShowTop), true), (nameof(TwitchBoardDesign.ShowRedeems), true), (nameof(TwitchBoardDesign.Layout), TwitchBoardDesign.LayoutColumn)))
        .WithPreset(Loc.T("mobile.designer.solo_la_meta"), Values((nameof(TwitchBoardDesign.ShowGoal), true), (nameof(TwitchBoardDesign.ShowTop), false), (nameof(TwitchBoardDesign.ShowRedeems), false)))
        .WithPreset(Loc.T("choice.barra"), Values((nameof(TwitchBoardDesign.ShowGoal), true), (nameof(TwitchBoardDesign.ShowTop), true), (nameof(TwitchBoardDesign.ShowRedeems), false), (nameof(TwitchBoardDesign.Layout), TwitchBoardDesign.LayoutRow)))
        .WithPreset(Loc.T("designer.twitch.ranking"), Values((nameof(TwitchBoardDesign.ShowGoal), false), (nameof(TwitchBoardDesign.ShowTop), true), (nameof(TwitchBoardDesign.ShowRedeems), false), (nameof(TwitchBoardDesign.TopCount), 5)));
}
