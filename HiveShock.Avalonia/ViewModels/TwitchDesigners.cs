using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Avalonia.Services;
using HiveShock.Overlays;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>Un nivel de bits en la leyenda: desde cuántos y su color.</summary>
public sealed record TierLegend(string Label, global::Avalonia.Media.IBrush Brush);

/// <summary>Inicio → Overlays → Twitch → Alertas: bits y canjes de puntos del canal.</summary>
public sealed partial class TwitchAlertDesignerViewModel : OverlayDesignerBase
{
    public TwitchAlertDesignerViewModel(MainViewModel shell) : base(shell)
    {
        Position = Watch(new ChoiceGroup(AlertDesign.PositionTop)
            .Add("choice.arriba", AlertDesign.PositionTop)
            .Add("choice.centro", AlertDesign.PositionCenter)
            .Add("choice.abajo", AlertDesign.PositionBottom));
        Style = Watch(new ChoiceGroup(AlertDesign.StyleBanner)
            .Add("choice.banner", AlertDesign.StyleBanner, "choice_tip.gema_o_puntos_a_la")
            .Add("choice.tarjeta", AlertDesign.StyleCard, "choice_tip.icono_grande_arriba_y_texto")
            .Add("choice.minima", AlertDesign.StyleMinimal, "choice_tip.una_pildora_de_texto_sin"));
        Enter = Watch(new ChoiceGroup(AlertDesign.EnterPop)
            .Add("choice.rebotar", AlertDesign.EnterPop)
            .Add("choice.caer", AlertDesign.EnterDrop)
            .Add("choice.deslizar", AlertDesign.EnterSlide)
            .Add("choice.aparecer", AlertDesign.EnterFade));
        BitsColor = Watch(ChoiceGroup.Accents(""));
        RedeemColor = Watch(new ChoiceGroup("")
            .AddColor("choice.twitch", "", TwitchAlertDesign.TwitchPurple)
            .AddColor("color.pink", "#FF4F9A")
            .AddColor("color.cyan", "#25D9F5")
            .AddColor("color.lime", "#7BE35A")
            .AddColor("choice.oro", "#EBA00A")
            .AddColor("color.red", "#FF5A4F")
            .AddColor("color.white", "#F7F7F7"));
    }

    public ChoiceGroup Position { get; }
    public ChoiceGroup Style { get; }
    public ChoiceGroup Enter { get; }
    public ChoiceGroup BitsColor { get; }
    public ChoiceGroup RedeemColor { get; }

    /// <summary>Colores de las gemas, para la leyenda del diseñador.</summary>
    public IReadOnlyList<TierLegend> Tiers { get; } = BitsTier.All
        .Select(t => new TierLegend(t.Min.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + "+",
            global::Avalonia.Media.Brush.Parse(t.Color)))
        .ToList();

    [ObservableProperty] private double _durationSeconds = 6;
    [ObservableProperty] private double _iconSize = 84;
    [ObservableProperty] private bool _showBits = true;
    [ObservableProperty] private bool _showRedemptions = true;
    [ObservableProperty] private decimal? _minBits = 0;
    [ObservableProperty] private decimal? _bigBits = 1000;
    [ObservableProperty] private decimal? _minCost = 0;
    [ObservableProperty] private string _bitsText = TwitchAlertDesign.DefaultBitsText;
    [ObservableProperty] private string _redeemText = TwitchAlertDesign.DefaultRedeemText;
    [ObservableProperty] private bool _showMessage = true;
    [ObservableProperty] private bool _showCost = true;
    [ObservableProperty] private bool _tierColors = true;
    [ObservableProperty] private bool _showEffect = true;
    [ObservableProperty] private string _effectText = TwitchAlertDesign.DefaultEffectText;
    [ObservableProperty] private bool _sound;
    [ObservableProperty] private double _volume = 0.5;
    [ObservableProperty] private TwitchAlertLook? _look;
    [ObservableProperty] private TwitchAlertRequest? _test;

    partial void OnDurationSecondsChanged(double value) => Persist();
    partial void OnIconSizeChanged(double value) => Persist();
    partial void OnShowBitsChanged(bool value) => Persist();
    partial void OnShowRedemptionsChanged(bool value) => Persist();
    partial void OnMinBitsChanged(decimal? value) => Persist();
    partial void OnBigBitsChanged(decimal? value) => Persist();
    partial void OnMinCostChanged(decimal? value) => Persist();
    partial void OnBitsTextChanged(string value) => Persist();
    partial void OnRedeemTextChanged(string value) => Persist();
    partial void OnShowMessageChanged(bool value) => Persist();
    partial void OnShowCostChanged(bool value) => Persist();
    partial void OnTierColorsChanged(bool value) => Persist();
    partial void OnShowEffectChanged(bool value) => Persist();
    partial void OnEffectTextChanged(string value) => Persist();
    partial void OnSoundChanged(bool value) => Persist();
    partial void OnVolumeChanged(double value) => Persist();

    private TwitchAlertDesign Current() => new TwitchAlertDesign
    {
        Position = Position.Value,
        Style = Style.Value,
        Enter = Enter.Value,
        DurationSeconds = DurationSeconds,
        IconSize = IconSize,
        ShowBits = ShowBits,
        ShowRedemptions = ShowRedemptions,
        MinBits = (int)Math.Clamp(MinBits ?? 0, 0, 1_000_000),
        BigBits = (int)Math.Clamp(BigBits ?? 0, 0, 1_000_000),
        MinCost = (int)Math.Clamp(MinCost ?? 0, 0, 10_000_000),
        BitsText = BitsText,
        RedeemText = RedeemText,
        ShowMessage = ShowMessage,
        ShowCost = ShowCost,
        TierColors = TierColors,
        ShowEffect = ShowEffect,
        EffectText = EffectText,
        BitsColor = BitsColor.Value,
        RedeemColor = RedeemColor.Value,
        Sound = Sound,
        Volume = Volume,
        Opacity = Transparency.OpacityValue,
        BackgroundOpacity = Transparency.BackgroundValue,
    }.Normalized();

    protected override void Save() => Shell.Prefs.TwitchAlertDesign = Current();

    protected override void ResetPrefs() => Shell.Prefs.TwitchAlertDesign = new TwitchAlertDesign();

    public override void Load()
    {
        Loading = true;
        var d = Shell.Prefs.ResolveTwitchAlertDesign();
        Position.Load(d.Position);
        Style.Load(d.Style);
        Enter.Load(d.Enter);
        BitsColor.Load(d.BitsColor);
        RedeemColor.Load(d.RedeemColor);
        DurationSeconds = d.DurationSeconds;
        IconSize = d.IconSize;
        ShowBits = d.ShowBits;
        ShowRedemptions = d.ShowRedemptions;
        MinBits = d.MinBits;
        BigBits = d.BigBits;
        MinCost = d.MinCost;
        BitsText = d.BitsText;
        RedeemText = d.RedeemText;
        ShowMessage = d.ShowMessage;
        ShowCost = d.ShowCost;
        TierColors = d.TierColors;
        ShowEffect = d.ShowEffect;
        EffectText = d.EffectText;
        Sound = d.Sound;
        Volume = d.Volume;
        LoadTransparency(d.Opacity, d.BackgroundOpacity);
        Loading = false;
        RefreshPreview();
    }

    public override void RefreshPreview() => Look = new TwitchAlertLook(Current(), Shell.Prefs, 1.5, NextVersion());

    /// <summary>Alerta de prueba en la vista previa, en OBS y en la ventana (no cuenta para el panel).</summary>
    [RelayCommand]
    private void TestAlert(string? kind)
    {
        // Con las reglas de verdad: la prueba enseña el efecto que lanzaría esa cantidad (o la primera recompensa).
        var menu = Shell.Overlays.TwitchMenu();
        string Effect(int bits) => TwitchEffectMenu.Match(menu, TwitchOverlayKinds.Bits, bits, null)?.Effect ?? "";
        var reward = menu.FirstOrDefault(m => m.Kind == TwitchOverlayKinds.Redeem);
        var big = Math.Max(Current().BigBits, 5000);
        var request = kind switch
        {
            "bits" => TwitchAlertRequest.Create(TwitchOverlayKinds.Bits, Loc.T("sample.viewer"), 100, null, Loc.T("sample.cheer_message"), Effect(100)),
            "big" => TwitchAlertRequest.Create(TwitchOverlayKinds.Bits, "SuperFan", big, null, Loc.T("sample.cheer_big_message"), Effect(big)),
            "small" => TwitchAlertRequest.Create(TwitchOverlayKinds.Bits, Loc.T("sample.new_viewer"), 1, null, null, Effect(1)),
            _ => TwitchAlertRequest.Create(TwitchOverlayKinds.Redeem, Loc.T("sample.viewer"), 500, reward?.Title ?? Loc.T("sample.reward_hydrate"), Loc.T("sample.reward_message"),
                reward?.Effect ?? ""),
        };
        Test = request;
        Shell.Overlays.PushTwitch(request.Kind, request.User, request.Amount, request.Title, request.Message, request.Effect);
    }

    [RelayCommand]
    private void ApplyPreset(string? preset) => Batch(() =>
    {
        switch (preset)
        {
            case "gemas":
                Position.Load(AlertDesign.PositionTop); Style.Load(AlertDesign.StyleBanner); Enter.Load(AlertDesign.EnterPop);
                TierColors = true; ShowMessage = true; ShowCost = true; DurationSeconds = 6; IconSize = 84;
                break;
            case "impacto":
                Position.Load(AlertDesign.PositionCenter); Style.Load(AlertDesign.StyleCard); Enter.Load(AlertDesign.EnterDrop);
                TierColors = true; ShowMessage = true; DurationSeconds = 8; IconSize = 140; BigBits = 500;
                break;
            case "discreta":
                Position.Load(AlertDesign.PositionBottom); Style.Load(AlertDesign.StyleMinimal); Enter.Load(AlertDesign.EnterSlide);
                DurationSeconds = 4; ShowCost = true;
                break;
            case "morado":
                Position.Load(AlertDesign.PositionTop); Style.Load(AlertDesign.StyleBanner); Enter.Load(AlertDesign.EnterFade);
                TierColors = false; BitsColor.Load(TwitchAlertDesign.TwitchPurple); RedeemColor.Load("");
                break;
        }
    });
}

/// <summary>Inicio → Overlays → Twitch → Panel: meta de bits, top de bits y últimos canjes.</summary>
public sealed partial class TwitchBoardDesignerViewModel : OverlayDesignerBase
{
    private TwitchTally? _simulated;

    public TwitchBoardDesignerViewModel(MainViewModel shell) : base(shell)
    {
        Layout = Watch(new ChoiceGroup(TwitchBoardDesign.LayoutColumn)
            .Add("choice.en_columna", TwitchBoardDesign.LayoutColumn, "choice_tip.un_bloque_debajo_de_otro")
            .Add("choice.en_fila", TwitchBoardDesign.LayoutRow, "choice_tip.bloques_uno_al_lado_de"));
        Celebrate = Watch(new ChoiceGroup(GoalDesign.CelebrateConfetti)
            .Add("choice.confeti", GoalDesign.CelebrateConfetti)
            .Add("choice.brillo", GoalDesign.CelebrateGlow)
            .Add("choice.nada", GoalDesign.CelebrateNone));
        Accent = Watch(new ChoiceGroup("")
            .AddColor("choice.twitch", "", TwitchAlertDesign.TwitchPurple)
            .AddColor("color.pink", "#FF4F9A")
            .AddColor("color.cyan", "#25D9F5")
            .AddColor("color.lime", "#7BE35A")
            .AddColor("choice.oro", "#EBA00A")
            .AddColor("color.red", "#FF5A4F")
            .AddColor("color.white", "#F7F7F7"));
        MenuTransition = Watch(new ChoiceGroup(GiftBoard.TransitionFade)
            .Add("choice.desvanecer", GiftBoard.TransitionFade)
            .Add("choice.deslizar", GiftBoard.TransitionSlide)
            .Add("choice.zoom", GiftBoard.TransitionZoom)
            .Add("choice.girar", GiftBoard.TransitionFlip)
            .Add("choice.sin_efecto", GiftBoard.TransitionNone));
        MenuTransition.Changed += () => OnPropertyChanged(nameof(MenuHasTransition));
        TitleColor = Watch(TextColors());
        TextColor = Watch(TextColors());
        NumberColor = Watch(TextColors());
    }

    /// <summary>Colores de texto: «General» (el de Overlays → General) y unos cuantos fijos.</summary>
    private static ChoiceGroup TextColors() => new ChoiceGroup("")
        .AddColor("choice.general", "", "#8A93A3")
        .AddColor("color.white", "#FFFFFF")
        .AddColor("choice.hueso", "#E6E1D6")
        .AddColor("choice.oro", "#FFD23F")
        .AddColor("choice.twitch", TwitchAlertDesign.TwitchPurple)
        .AddColor("color.cyan", "#25D9F5")
        .AddColor("choice.negro", "#111111");

    public ChoiceGroup Layout { get; }
    public ChoiceGroup Celebrate { get; }
    public ChoiceGroup Accent { get; }
    public ChoiceGroup MenuTransition { get; }
    public ChoiceGroup TitleColor { get; }
    public ChoiceGroup TextColor { get; }
    public ChoiceGroup NumberColor { get; }

    /// <summary>Colores de la paleta de texto (para el selector «Otro»).</summary>
    public string TextColorsKnown => "#FFFFFF,#E6E1D6,#FFD23F," + TwitchAlertDesign.TwitchPurple + ",#25D9F5,#111111";

    [ObservableProperty] private bool _showGoal = true;
    [ObservableProperty] private string _goalTitle = TwitchBoardDesign.DefaultGoalTitle;
    [ObservableProperty] private decimal? _goalTarget = 1000;
    [ObservableProperty] private bool _goalOverflow = true;
    [ObservableProperty] private bool _showTop = true;
    [ObservableProperty] private string _topTitle = TwitchBoardDesign.DefaultTopTitle;
    [ObservableProperty] private double _topCount = 3;
    [ObservableProperty] private bool _showRedeems = true;
    [ObservableProperty] private string _redeemTitle = TwitchBoardDesign.DefaultRedeemTitle;
    [ObservableProperty] private double _redeemCount = 3;
    [ObservableProperty] private bool _showCost = true;
    [ObservableProperty] private double _barThickness = 10;
    [ObservableProperty] private bool _barShine = true;
    [ObservableProperty] private bool _tierColors;
    [ObservableProperty] private bool _showMenu = true;
    [ObservableProperty] private string _menuTitle = TwitchBoardDesign.DefaultMenuTitle;
    [ObservableProperty] private double _menuCount = 6;
    [ObservableProperty] private bool _menuBits = true;
    [ObservableProperty] private bool _menuRewards = true;
    [ObservableProperty] private bool _menuRotate = true;
    [ObservableProperty] private double _menuRotateSeconds = 6;
    [ObservableProperty] private double _menuTransitionMs = 600;
    [ObservableProperty] private bool _menuShowProgress = true;
    [ObservableProperty] private bool _menuJumpToHit = true;
    [ObservableProperty] private bool _customFonts;
    [ObservableProperty] private double _titleSize = 16;
    [ObservableProperty] private double _textSize = 14;
    [ObservableProperty] private double _numberSize = 30;
    [ObservableProperty] private double _blockWidth = 240;
    [ObservableProperty] private double _gap = 14;
    [ObservableProperty] private double _cornerRadius = 14;

    /// <summary>La transición tiene duración (no es «Sin efecto»).</summary>
    public bool MenuHasTransition => MenuTransition.Value != GiftBoard.TransitionNone;
    [ObservableProperty] private string _menuSummary = "";
    [ObservableProperty] private TwitchBoardPreview? _preview;
    [ObservableProperty] private string _summary = "";

    partial void OnShowGoalChanged(bool value) => Persist();
    partial void OnGoalTitleChanged(string value) => Persist();
    partial void OnGoalTargetChanged(decimal? value) => Persist();
    partial void OnGoalOverflowChanged(bool value) => Persist();
    partial void OnShowTopChanged(bool value) => Persist();
    partial void OnTopTitleChanged(string value) => Persist();
    partial void OnTopCountChanged(double value) => Persist();
    partial void OnShowRedeemsChanged(bool value) => Persist();
    partial void OnRedeemTitleChanged(string value) => Persist();
    partial void OnRedeemCountChanged(double value) => Persist();
    partial void OnShowCostChanged(bool value) => Persist();
    partial void OnBarThicknessChanged(double value) => Persist();
    partial void OnBarShineChanged(bool value) => Persist();
    partial void OnTierColorsChanged(bool value) => Persist();
    partial void OnShowMenuChanged(bool value) => Persist();
    partial void OnMenuTitleChanged(string value) => Persist();
    partial void OnMenuCountChanged(double value) => Persist();
    partial void OnMenuBitsChanged(bool value) => Persist();
    partial void OnMenuRewardsChanged(bool value) => Persist();
    partial void OnMenuRotateChanged(bool value) => Persist();
    partial void OnMenuRotateSecondsChanged(double value) => Persist();
    partial void OnMenuTransitionMsChanged(double value) => Persist();
    partial void OnMenuShowProgressChanged(bool value) => Persist();
    partial void OnMenuJumpToHitChanged(bool value) => Persist();
    partial void OnCustomFontsChanged(bool value) => Persist();
    partial void OnTitleSizeChanged(double value) => Persist();
    partial void OnTextSizeChanged(double value) => Persist();
    partial void OnNumberSizeChanged(double value) => Persist();
    partial void OnBlockWidthChanged(double value) => Persist();
    partial void OnGapChanged(double value) => Persist();
    partial void OnCornerRadiusChanged(double value) => Persist();

    private TwitchBoardDesign Current() => new TwitchBoardDesign
    {
        Layout = Layout.Value,
        ShowGoal = ShowGoal,
        GoalTitle = GoalTitle,
        GoalTarget = (int)Math.Clamp(GoalTarget ?? 1000, 1, 10_000_000),
        GoalOverflow = GoalOverflow,
        ShowTop = ShowTop,
        TopTitle = TopTitle,
        TopCount = (int)Math.Round(TopCount),
        ShowRedeems = ShowRedeems,
        RedeemTitle = RedeemTitle,
        RedeemCount = (int)Math.Round(RedeemCount),
        ShowCost = ShowCost,
        BarThickness = BarThickness,
        BarShine = BarShine,
        TierColors = TierColors,
        ShowMenu = ShowMenu,
        MenuTitle = MenuTitle,
        MenuCount = (int)Math.Round(MenuCount),
        MenuBits = MenuBits,
        MenuRewards = MenuRewards,
        MenuRotate = MenuRotate,
        MenuRotateSeconds = MenuRotateSeconds,
        MenuTransition = MenuTransition.Value,
        MenuTransitionMs = (int)Math.Round(MenuTransitionMs),
        MenuShowProgress = MenuShowProgress,
        MenuJumpToHit = MenuJumpToHit,
        TitleSize = CustomFonts ? TitleSize : 0,
        TextSize = CustomFonts ? TextSize : 0,
        NumberSize = CustomFonts ? NumberSize : 0,
        TitleColor = TitleColor.Value,
        TextColor = TextColor.Value,
        NumberColor = NumberColor.Value,
        BlockWidth = BlockWidth,
        Gap = Gap,
        CornerRadius = CornerRadius,
        Celebrate = Celebrate.Value,
        AccentColor = Accent.Value,
        Opacity = Transparency.OpacityValue,
        BackgroundOpacity = Transparency.BackgroundValue,
    }.Normalized();

    protected override void Save() => Shell.Prefs.TwitchBoardDesign = Current();

    protected override void ResetPrefs() => Shell.Prefs.TwitchBoardDesign = new TwitchBoardDesign();

    public override void Load()
    {
        Loading = true;
        var d = Shell.Prefs.ResolveTwitchBoardDesign();
        Layout.Load(d.Layout);
        Celebrate.Load(d.Celebrate);
        Accent.Load(d.AccentColor);
        ShowGoal = d.ShowGoal;
        GoalTitle = d.GoalTitle;
        GoalTarget = d.GoalTarget;
        GoalOverflow = d.GoalOverflow;
        ShowTop = d.ShowTop;
        TopTitle = d.TopTitle;
        TopCount = d.TopCount;
        ShowRedeems = d.ShowRedeems;
        RedeemTitle = d.RedeemTitle;
        RedeemCount = d.RedeemCount;
        ShowCost = d.ShowCost;
        BarThickness = d.BarThickness;
        BarShine = d.BarShine;
        TierColors = d.TierColors;
        ShowMenu = d.ShowMenu;
        MenuTitle = d.MenuTitle;
        MenuCount = d.MenuCount;
        MenuBits = d.MenuBits;
        MenuRewards = d.MenuRewards;
        MenuRotate = d.MenuRotate;
        MenuRotateSeconds = d.MenuRotateSeconds;
        MenuTransition.Load(d.MenuTransition);
        MenuTransitionMs = d.MenuTransitionMs;
        MenuShowProgress = d.MenuShowProgress;
        MenuJumpToHit = d.MenuJumpToHit;
        // Sin letra propia, los deslizadores parten de la general para que el cambio se note poco a poco.
        CustomFonts = d.TitleSize > 0 || d.TextSize > 0 || d.NumberSize > 0;
        TitleSize = d.ResolveTitleSize(OverlayLook.TitleSize(Shell.Prefs));
        TextSize = d.ResolveTextSize(OverlayLook.GiftNameSize(Shell.Prefs));
        NumberSize = d.ResolveNumberSize(OverlayLook.NumberSize(Shell.Prefs));
        TitleColor.Load(d.TitleColor);
        TextColor.Load(d.TextColor);
        NumberColor.Load(d.NumberColor);
        BlockWidth = d.BlockWidth;
        Gap = d.Gap;
        CornerRadius = d.CornerRadius;
        LoadTransparency(d.Opacity, d.BackgroundOpacity);
        Loading = false;
        RefreshPreview();
    }

    /// <summary>La tabla de efectos real; sin reglas de Twitch, una de muestra para ver cómo queda.</summary>
    private IReadOnlyList<TwitchMenuItem> MenuOrSample(out bool sample)
    {
        var real = Shell.Overlays.TwitchMenu();
        sample = real.Count == 0;
        return sample
            ?
            [
                new TwitchMenuItem(TwitchOverlayKinds.Bits, 100, "", Loc.T("sample.effect_heal")),
                new TwitchMenuItem(TwitchOverlayKinds.Bits, 500, "", Loc.T("sample.effect_zombie")),
                new TwitchMenuItem(TwitchOverlayKinds.Bits, 1000, "", Loc.T("sample.effect_rain")),
                new TwitchMenuItem(TwitchOverlayKinds.Redeem, 0, Loc.T("sample.reward_hydrate"), Loc.T("sample.effect_heal")),
            ]
            : real;
    }

    /// <summary>El registro real si tiene algo; si está vacío, uno de muestra para ver cada ajuste.</summary>
    private TwitchTally RealOrSample(out bool sample)
    {
        var real = Shell.Prefs.ResolveTwitchTally();
        sample = real.BitsTotal == 0 && real.Redeems.Count == 0;
        if (!sample)
        {
            return real;
        }

        var now = DateTimeOffset.UtcNow;
        return TwitchTally.Empty
            .AddCheer("NovaGamer", 500)
            .AddCheer("Lupita_88", 250)
            .AddCheer("ElProfe", 100)
            .AddCheer("Kira", 40)
            .AddRedeem("Mateo", Loc.T("sample.reward_hydrate"), 100, now.AddMinutes(-3))
            .AddRedeem("Sofía", Loc.T("sample.reward_weapon"), 1500, now.AddMinutes(-2))
            .AddRedeem("Leo", Loc.T("sample.effect_zombie"), 3000, now.AddMinutes(-1));
    }

    public override void RefreshPreview()
    {
        var tally = _simulated ?? RealOrSample(out _);
        _ = RealOrSample(out var sample);
        var d = Current();
        var menu = MenuOrSample(out var menuSample);
        Preview = new TwitchBoardPreview(tally, d, Shell.Prefs, 1.5, NextVersion(), menu);
        MenuSummary = menuSample
            ? Loc.T("twitch_board.menu_sample")
            : Loc.T("twitch_board.menu_summary",
                  menu.Count(m => m.Kind == TwitchOverlayKinds.Bits && !m.Hidden),
                  menu.Count(m => m.Kind == TwitchOverlayKinds.Redeem && !m.Hidden)) +
              (menu.Count(m => m.Hidden) is var hidden and > 0
                  ? " " + Loc.Instance.Plural("twitch_board.menu_hidden", hidden)
                  : "") +
              " " + Loc.T("twitch_board.menu_hint");
        var real = Shell.Prefs.ResolveTwitchTally();
        Summary = (_simulated != null ? Loc.T("twitch_board.simulating") + " " : sample ? Loc.T("common.sample_preview") + " " : "") +
                  Loc.Instance.Plural("twitch_board.session_bits", real.Cheerers.Count, real.BitsTotal) +
                  " · " + Loc.Instance.Plural("twitch_board.session_redeems", real.Redeems.Count) +
                  " · " + Loc.T("twitch_board.session_goal", d.Percent(real.BitsTotal));
    }

    /// <summary>Llegaron bits o un canje de verdad: la vista previa vuelve a lo real.</summary>
    public void SyncWithTally()
    {
        _simulated = null;
        RefreshPreview();
    }

    /// <summary>Solo en la vista previa: suma bits (o un canje) para ver la barra, el top y la celebración.</summary>
    [RelayCommand]
    private void Simulate(string? what)
    {
        var tally = _simulated ?? RealOrSample(out _);
        var names = new[] { "NovaGamer", "Lupita_88", "ElProfe", "Kira", "Zeta" };
        var who = names[Random.Shared.Next(names.Length)];
        _simulated = what switch
        {
            "redeem" => tally.AddRedeem(who, new[] { Loc.T("sample.reward_hydrate"), Loc.T("sample.reward_weapon"), Loc.T("sample.effect_zombie") }[Random.Shared.Next(3)],
                Random.Shared.Next(1, 30) * 100),
            "goal" => tally.AddCheer(who, Math.Max(1, Current().GoalTarget - tally.BitsTotal)),
            _ => tally.AddCheer(who, 100),
        };
        RefreshPreview();
    }

    /// <summary>Quita la simulación y vuelve a enseñar lo real.</summary>
    [RelayCommand]
    private void StopSimulation() => SyncWithTally();

    /// <summary>Empieza de cero la meta, el top y los canjes (p. ej. al empezar otro directo). Afecta a OBS.</summary>
    [RelayCommand]
    private async Task ResetSessionAsync()
    {
        if (!await Shell.Dialogs.ConfirmAsync(
                Loc.T("twitch_board.reset_title"),
                Loc.T("twitch_board.reset_confirm")))
        {
            return;
        }

        Shell.Prefs.TwitchTally = TwitchTally.Empty;
        Shell.Prefs.Save();
        Shell.Overlays.RefreshTwitchTally(TwitchTally.Empty);
        SyncWithTally();
    }

    [RelayCommand]
    private void ApplyPreset(string? preset) => Batch(() =>
    {
        switch (preset)
        {
            case "completo":
                Layout.Load(TwitchBoardDesign.LayoutColumn); ShowGoal = true; ShowTop = true; ShowRedeems = true;
                TopCount = 3; RedeemCount = 3; BarThickness = 10; BarShine = true;
                break;
            case "meta":
                Layout.Load(TwitchBoardDesign.LayoutColumn); ShowGoal = true; ShowTop = false; ShowRedeems = false;
                BarThickness = 14; BarShine = true; TierColors = true;
                break;
            case "barra":
                Layout.Load(TwitchBoardDesign.LayoutRow); ShowGoal = true; ShowTop = true; ShowRedeems = true;
                TopCount = 1; RedeemCount = 1; BarThickness = 8;
                break;
            case "ranking":
                Layout.Load(TwitchBoardDesign.LayoutColumn); ShowGoal = false; ShowTop = true; ShowRedeems = false;
                TopCount = 5;
                break;
        }
    });
}
