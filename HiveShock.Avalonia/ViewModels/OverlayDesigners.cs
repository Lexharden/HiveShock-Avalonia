using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Avalonia.Services;
using HiveShock.Hosting;
using HiveShock.Live;
using HiveShock.Overlays;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>
/// Base de los diseñadores de overlay: carga sin disparar guardados, guarda en preferencias y avisa a web y ventanas.
/// Cada propiedad o grupo que cambia llama a <see cref="Persist"/>.
/// </summary>
public abstract partial class OverlayDesignerBase : ViewModelBase
{
    protected readonly MainViewModel Shell;
    protected bool Loading;
    private int _version;

    protected OverlayDesignerBase(MainViewModel shell)
    {
        Shell = shell;
        Transparency.Changed += Persist;
    }

    /// <summary>Opacidad del overlay y de su fondo (mismo bloque en todos los diseñadores).</summary>
    public OpacitySettings Transparency { get; } = new();

    /// <summary>Cambió el idioma: resumen y vista previa (datos de muestra) en el nuevo.</summary>
    public override void OnLanguageChanged()
    {
        RefreshPreview();
        base.OnLanguageChanged();
    }

    /// <summary>Carga la opacidad guardada; el fondo propio parte de la opacidad general.</summary>
    protected void LoadTransparency(double opacity, double background) =>
        Transparency.Load(opacity, background, OverlayLook.BackgroundOpacity(Shell.Prefs));

    protected int NextVersion() => ++_version;

    /// <summary>Guarda el diseño en preferencias y lo publica.</summary>
    protected void Persist()
    {
        if (Loading)
        {
            return;
        }

        Save();
        Shell.Prefs.Save();
        Shell.Overlays.RefreshDesigns(Shell.Prefs);
        RefreshPreview();
    }

    protected ChoiceGroup Watch(ChoiceGroup group)
    {
        group.Changed += Persist;
        return group;
    }

    /// <summary>Copia lo que hay en pantalla a las preferencias.</summary>
    protected abstract void Save();

    /// <summary>Pone en pantalla lo guardado.</summary>
    public abstract void Load();

    public abstract void RefreshPreview();

    [RelayCommand]
    private void Reset()
    {
        ResetPrefs();
        Load();
        Persist();
    }

    protected abstract void ResetPrefs();

    /// <summary>Aplica varios cambios de golpe (plantillas) y guarda una sola vez.</summary>
    protected void Batch(Action change)
    {
        Loading = true;
        try
        {
            change();
        }
        finally
        {
            Loading = false;
        }

        Persist();
    }
}

/// <summary>Inicio → Overlays → Contador.</summary>
public sealed partial class CounterDesignerViewModel : OverlayDesignerBase
{
    private int? _previewValue;

    public CounterDesignerViewModel(MainViewModel shell) : base(shell)
    {
        Style = Watch(new ChoiceGroup(CounterDesign.StyleCard)
            .Add("choice.tarjeta", CounterDesign.StyleCard, "choice_tip.titulo_y_numero_grande")
            .Add("choice.pildora", CounterDesign.StyleBadge, "choice_tip.compacto_en_horizontal")
            .Add("choice.solo_numero", CounterDesign.StyleMinimal, "choice_tip.sin_fondo_con_contorno"));
        Icon = Watch(new ChoiceGroup(CounterDesign.IconAuto)
            .Add("choice.automatico", CounterDesign.IconAuto, "choice_tip.corazon_con_vidas_calavera_con")
            .Add("choice.corazon", CounterDesign.IconHeart)
            .Add("choice.calavera", CounterDesign.IconSkull)
            .Add("choice.estrella", CounterDesign.IconStar)
            .Add("choice.ninguno", CounterDesign.IconNone));
        TitlePosition = Watch(new ChoiceGroup(CounterDesign.TitleTop)
            .Add("choice.arriba", CounterDesign.TitleTop)
            .Add("choice.abajo", CounterDesign.TitleBottom)
            .Add("choice.oculto", CounterDesign.TitleHidden));
        Change = Watch(new ChoiceGroup(CounterDesign.ChangePop)
            .Add("choice.latido", CounterDesign.ChangePop)
            .Add("choice.rebote", CounterDesign.ChangeBounce)
            .Add("choice.rodar", CounterDesign.ChangeRoll, "choice_tip.el_numero_viejo_sale_por")
            .Add("choice.ninguna", CounterDesign.ChangeNone));
        Accent = Watch(ChoiceGroup.Accents(""));
    }

    public ChoiceGroup Style { get; }
    public ChoiceGroup Icon { get; }
    public ChoiceGroup TitlePosition { get; }
    public ChoiceGroup Change { get; }
    public ChoiceGroup Accent { get; }

    [ObservableProperty] private bool _flashOnChange = true;
    [ObservableProperty] private bool _showDelta = true;
    [ObservableProperty] private decimal? _warnAt = 0;
    [ObservableProperty] private CounterPreview? _preview;

    partial void OnFlashOnChangeChanged(bool value) => Persist();
    partial void OnShowDeltaChanged(bool value) => Persist();
    partial void OnWarnAtChanged(decimal? value) => Persist();

    private CounterDesign Current() => new CounterDesign
    {
        Style = Style.Value,
        Icon = Icon.Value,
        TitlePosition = TitlePosition.Value,
        ChangeAnimation = Change.Value,
        FlashOnChange = FlashOnChange,
        ShowDelta = ShowDelta,
        WarnAt = (int)Math.Clamp(WarnAt ?? 0, 0, 100_000),
        AccentColor = Accent.Value,
        Opacity = Transparency.OpacityValue,
        BackgroundOpacity = Transparency.BackgroundValue,
    }.Normalized();

    protected override void Save() => Shell.Prefs.CounterDesign = Current();

    protected override void ResetPrefs() => Shell.Prefs.CounterDesign = new CounterDesign();

    public override void Load()
    {
        Loading = true;
        var d = Shell.Prefs.ResolveCounterDesign();
        Style.Load(d.Style);
        Icon.Load(d.Icon);
        TitlePosition.Load(d.TitlePosition);
        Change.Load(d.ChangeAnimation);
        Accent.Load(d.AccentColor);
        FlashOnChange = d.FlashOnChange;
        ShowDelta = d.ShowDelta;
        WarnAt = d.WarnAt;
        LoadTransparency(d.Opacity, d.BackgroundOpacity);
        Loading = false;
        RefreshPreview();
    }

    public override void RefreshPreview()
    {
        var counter = Shell.Runtime.DeathCounter;
        Preview = new CounterPreview(
            Shell.Prefs.ResolveOverlayTitle(),
            _previewValue ?? counter.Value,
            counter.Mode == DeathCounterMode.Lives,
            Current(),
            Shell.Prefs,
            1.5,
            NextVersion());
    }

    /// <summary>El contador de verdad cambió: la vista previa vuelve a enseñarlo (y anima el cambio).</summary>
    public void SyncWithCounter()
    {
        _previewValue = null;
        RefreshPreview();
    }

    /// <summary>Solo en la vista previa: no toca el contador del juego.</summary>
    [RelayCommand]
    private void TestStep(string? step)
    {
        var delta = int.TryParse(step, out var n) ? n : -1;
        _previewValue = Math.Max(0, (_previewValue ?? Shell.Runtime.DeathCounter.Value) + delta);
        RefreshPreview();
    }

    [RelayCommand]
    private void ApplyPreset(string? preset) => Batch(() =>
    {
        switch (preset)
        {
            case "clasico":
                Style.Load(CounterDesign.StyleCard); Icon.Load(CounterDesign.IconAuto); TitlePosition.Load(CounterDesign.TitleTop);
                Change.Load(CounterDesign.ChangePop); FlashOnChange = true; ShowDelta = true;
                break;
            case "pildora":
                Style.Load(CounterDesign.StyleBadge); Icon.Load(CounterDesign.IconHeart); TitlePosition.Load(CounterDesign.TitleTop);
                Change.Load(CounterDesign.ChangeBounce); FlashOnChange = true; ShowDelta = true;
                break;
            case "arcade":
                Style.Load(CounterDesign.StyleMinimal); Icon.Load(CounterDesign.IconStar); TitlePosition.Load(CounterDesign.TitleBottom);
                Change.Load(CounterDesign.ChangeRoll); FlashOnChange = true; ShowDelta = false;
                break;
            case "hardcore":
                Style.Load(CounterDesign.StyleCard); Icon.Load(CounterDesign.IconSkull); TitlePosition.Load(CounterDesign.TitleTop);
                Change.Load(CounterDesign.ChangePop); FlashOnChange = true; ShowDelta = true; WarnAt = 3; Accent.Load("#FF5A4F");
                break;
        }
    });
}

/// <summary>Inicio → Overlays → Metas.</summary>
public sealed partial class GoalDesignerViewModel : OverlayDesignerBase
{
    private IReadOnlyList<GoalSnapshot>? _simulated;

    public GoalDesignerViewModel(MainViewModel shell) : base(shell)
    {
        Style = Watch(new ChoiceGroup(GoalDesign.StyleCard)
            .Add("choice.tarjeta", GoalDesign.StyleCard, "choice_tip.iconos_nombre_numero_grande_y")
            .Add("choice.barra", GoalDesign.StyleBar, "choice_tip.una_fila_compacta_por_meta")
            .Add("choice.anillo", GoalDesign.StyleRing, "choice_tip.anillo_de_progreso_con_el"));
        Transition = Watch(ChoiceGroup.Transitions(GiftBoard.TransitionSlide));
        Celebrate = Watch(new ChoiceGroup(GoalDesign.CelebrateConfetti)
            .Add("choice.confeti", GoalDesign.CelebrateConfetti)
            .Add("choice.brillo", GoalDesign.CelebrateGlow)
            .Add("choice.nada", GoalDesign.CelebrateNone));
        Accent = Watch(ChoiceGroup.Accents(""));
        Transition.Changed += () => OnPropertyChanged(nameof(HasTransition));
    }

    public ChoiceGroup Style { get; }
    public ChoiceGroup Transition { get; }
    public ChoiceGroup Celebrate { get; }
    public ChoiceGroup Accent { get; }

    public bool HasTransition => Transition.Value != GiftBoard.TransitionNone;

    [ObservableProperty] private double _columns = 1;
    [ObservableProperty] private double _maxVisible = 3;
    [ObservableProperty] private bool _rotate = true;
    [ObservableProperty] private double _rotateSeconds = 8;
    [ObservableProperty] private double _transitionMs = 600;
    [ObservableProperty] private double _barThickness = 8;
    [ObservableProperty] private bool _barShine = true;
    [ObservableProperty] private bool _showIcons = true;
    [ObservableProperty] private bool _showCount = true;
    [ObservableProperty] private bool _showPercent;
    [ObservableProperty] private bool _hideCompleted;
    [ObservableProperty] private GoalPreview? _preview;
    [ObservableProperty] private string _summary = "";

    partial void OnColumnsChanged(double value) => Persist();
    partial void OnMaxVisibleChanged(double value) => Persist();
    partial void OnRotateChanged(bool value) => Persist();
    partial void OnRotateSecondsChanged(double value) => Persist();
    partial void OnTransitionMsChanged(double value) => Persist();
    partial void OnBarThicknessChanged(double value) => Persist();
    partial void OnBarShineChanged(bool value) => Persist();
    partial void OnShowIconsChanged(bool value) => Persist();
    partial void OnShowCountChanged(bool value) => Persist();
    partial void OnShowPercentChanged(bool value) => Persist();
    partial void OnHideCompletedChanged(bool value) => Persist();

    private GoalDesign Current() => new GoalDesign
    {
        Style = Style.Value,
        Columns = (int)Math.Round(Columns),
        MaxVisible = (int)Math.Round(MaxVisible),
        Rotate = Rotate,
        RotateSeconds = RotateSeconds,
        Transition = Transition.Value,
        TransitionMs = (int)Math.Round(TransitionMs),
        BarThickness = BarThickness,
        BarShine = BarShine,
        ShowIcons = ShowIcons,
        ShowCount = ShowCount,
        ShowPercent = ShowPercent,
        HideCompleted = HideCompleted,
        Celebrate = Celebrate.Value,
        AccentColor = Accent.Value,
        Opacity = Transparency.OpacityValue,
        BackgroundOpacity = Transparency.BackgroundValue,
    }.Normalized();

    protected override void Save() => Shell.Prefs.GoalDesign = Current();

    protected override void ResetPrefs() => Shell.Prefs.GoalDesign = new GoalDesign();

    public override void Load()
    {
        Loading = true;
        var d = Shell.Prefs.ResolveGoalDesign();
        Style.Load(d.Style);
        Transition.Load(d.Transition);
        Celebrate.Load(d.Celebrate);
        Accent.Load(d.AccentColor);
        Columns = d.Columns;
        MaxVisible = d.MaxVisible;
        Rotate = d.Rotate;
        RotateSeconds = d.RotateSeconds;
        TransitionMs = d.TransitionMs;
        BarThickness = d.BarThickness;
        BarShine = d.BarShine;
        ShowIcons = d.ShowIcons;
        ShowCount = d.ShowCount;
        ShowPercent = d.ShowPercent;
        HideCompleted = d.HideCompleted;
        LoadTransparency(d.Opacity, d.BackgroundOpacity);
        Loading = false;
        OnPropertyChanged(nameof(HasTransition));
        RefreshPreview();
    }

    private IReadOnlyList<GoalSnapshot> RealOrSample(out bool sample)
    {
        var real = Shell.Runtime.Goals.Snapshots().ToList();
        sample = real.Count == 0;
        if (!sample)
        {
            return real;
        }

        // Sin metas configuradas se enseñan unas de muestra con regalos de la lista.
        var keys = (Shell.Gifts?.Models ?? []).Where(g => g.HasImage).Select(g => g.Id.Length > 0 ? g.Id : g.Gift).Take(4).ToList();
        string Key(int i) => keys.Count > 0 ? keys[i % keys.Count] : "";
        return
        [
            new GoalSnapshot { Id = "demo1", Label = Loc.T("sample.goal_roses"), Count = 3, Need = 5, Keys = [Key(0)] },
            new GoalSnapshot { Id = "demo2", Label = Loc.T("sample.goal_boss"), Count = 1, Need = 2, Keys = [Key(1)] },
            new GoalSnapshot { Id = "demo3", Label = Loc.T("sample.goal_donuts"), Count = 7, Need = 10, Keys = [Key(2)] },
            new GoalSnapshot { Id = "demo4", Label = Loc.T("sample.goal_chaos"), Count = 0, Need = 3, Keys = [Key(3)] },
        ];
    }

    public override void RefreshPreview()
    {
        var goals = _simulated ?? RealOrSample(out _);
        _ = RealOrSample(out var sample);
        var d = Current();
        Preview = new GoalPreview(goals, key => Shell.Overlays.GiftLookup?.Invoke(key), d, Shell.Prefs, 1.5, NextVersion());
        var visible = d.Visible(goals).Count;
        var pages = d.PageCount(visible);
        Summary = (sample ? Loc.T("goal_board.sample") + " " : "") +
                  Loc.Instance.Plural("goal_board.count", visible) +
                  (pages > 1 ? Loc.T("board.summary_rotate_pages", pages, d.RotateSeconds) : "");
    }

    /// <summary>Las metas de verdad cambiaron (progreso o edición).</summary>
    public void SyncWithGoals()
    {
        _simulated = null;
        RefreshPreview();
    }

    /// <summary>Solo en la vista previa: suma uno a una meta (y la completa si toca) para ver barra y celebración.</summary>
    [RelayCommand]
    private void TestProgress()
    {
        var goals = (_simulated ?? RealOrSample(out _)).ToList();
        if (goals.Count == 0)
        {
            return;
        }

        var i = goals.FindIndex(g => g.Count < g.Need && !g.Closed);
        if (i < 0)
        {
            goals = goals.Select(g => new GoalSnapshot { Id = g.Id, Label = g.Label, Count = 0, Need = g.Need, Keys = g.Keys, Repeat = g.Repeat }).ToList();
            i = 0;
        }

        var goal = goals[i];
        goals[i] = new GoalSnapshot
        {
            Id = goal.Id, Label = goal.Label, Need = goal.Need, Keys = goal.Keys, Repeat = goal.Repeat,
            Count = Math.Min(goal.Need, goal.Count + 1),
        };
        _simulated = goals;
        RefreshPreview();
    }

    [RelayCommand]
    private void ApplyPreset(string? preset) => Batch(() =>
    {
        switch (preset)
        {
            case "tarjetas":
                Style.Load(GoalDesign.StyleCard); Columns = 2; MaxVisible = 4; Transition.Load(GiftBoard.TransitionSlide);
                ShowIcons = true; ShowCount = true; ShowPercent = true; Celebrate.Load(GoalDesign.CelebrateConfetti);
                break;
            case "lista":
                Style.Load(GoalDesign.StyleBar); Columns = 1; MaxVisible = 3; Transition.Load(GiftBoard.TransitionFade);
                ShowIcons = true; ShowCount = true; ShowPercent = false; BarThickness = 8;
                break;
            case "anillos":
                Style.Load(GoalDesign.StyleRing); Columns = 4; MaxVisible = 4; Transition.Load(GiftBoard.TransitionZoom);
                ShowIcons = true; ShowCount = true; BarThickness = 9; Celebrate.Load(GoalDesign.CelebrateConfetti);
                break;
            case "foco":
                Style.Load(GoalDesign.StyleCard); Columns = 1; MaxVisible = 1; Rotate = true; RotateSeconds = 6;
                Transition.Load(GiftBoard.TransitionFlip); ShowPercent = true;
                break;
        }
    });
}

/// <summary>Inicio → Overlays → Alertas.</summary>
public sealed partial class AlertDesignerViewModel : OverlayDesignerBase
{
    public AlertDesignerViewModel(MainViewModel shell) : base(shell)
    {
        Position = Watch(new ChoiceGroup(AlertDesign.PositionTop)
            .Add("choice.arriba", AlertDesign.PositionTop)
            .Add("choice.centro", AlertDesign.PositionCenter)
            .Add("choice.abajo", AlertDesign.PositionBottom));
        Style = Watch(new ChoiceGroup(AlertDesign.StyleBanner)
            .Add("choice.banner", AlertDesign.StyleBanner, "choice_tip.imagen_a_la_izquierda_y")
            .Add("choice.tarjeta", AlertDesign.StyleCard, "choice_tip.imagen_grande_arriba")
            .Add("choice.minima", AlertDesign.StyleMinimal, "choice_tip.una_pildora_de_texto"));
        Enter = Watch(new ChoiceGroup(AlertDesign.EnterDrop)
            .Add("choice.caer", AlertDesign.EnterDrop)
            .Add("choice.rebotar", AlertDesign.EnterPop)
            .Add("choice.deslizar", AlertDesign.EnterSlide)
            .Add("choice.aparecer", AlertDesign.EnterFade));
        Accent = Watch(ChoiceGroup.Accents(""));
    }

    public ChoiceGroup Position { get; }
    public ChoiceGroup Style { get; }
    public ChoiceGroup Enter { get; }
    public ChoiceGroup Accent { get; }

    [ObservableProperty] private double _durationSeconds = 6;
    [ObservableProperty] private double _imageSize = 84;
    [ObservableProperty] private bool _showGifts = true;
    [ObservableProperty] private bool _showFollows = true;
    [ObservableProperty] private decimal? _minDiamonds = 0;
    [ObservableProperty] private decimal? _bigDiamonds = 1000;
    [ObservableProperty] private string _giftText = AlertDesign.DefaultGiftText;
    [ObservableProperty] private string _followText = AlertDesign.DefaultFollowText;
    [ObservableProperty] private bool _sound;
    [ObservableProperty] private double _volume = 0.5;
    [ObservableProperty] private AlertLook? _look;
    [ObservableProperty] private AlertRequest? _test;

    partial void OnDurationSecondsChanged(double value) => Persist();
    partial void OnImageSizeChanged(double value) => Persist();
    partial void OnShowGiftsChanged(bool value) => Persist();
    partial void OnShowFollowsChanged(bool value) => Persist();
    partial void OnMinDiamondsChanged(decimal? value) => Persist();
    partial void OnBigDiamondsChanged(decimal? value) => Persist();
    partial void OnGiftTextChanged(string value) => Persist();
    partial void OnFollowTextChanged(string value) => Persist();
    partial void OnSoundChanged(bool value) => Persist();
    partial void OnVolumeChanged(double value) => Persist();

    private AlertDesign Current() => new AlertDesign
    {
        Position = Position.Value,
        Style = Style.Value,
        Enter = Enter.Value,
        DurationSeconds = DurationSeconds,
        ImageSize = ImageSize,
        ShowGifts = ShowGifts,
        ShowFollows = ShowFollows,
        MinDiamonds = (int)Math.Clamp(MinDiamonds ?? 0, 0, 1_000_000),
        BigDiamonds = (int)Math.Clamp(BigDiamonds ?? 0, 0, 1_000_000),
        GiftText = GiftText,
        FollowText = FollowText,
        Sound = Sound,
        Volume = Volume,
        AccentColor = Accent.Value,
        Opacity = Transparency.OpacityValue,
        BackgroundOpacity = Transparency.BackgroundValue,
    }.Normalized();

    protected override void Save() => Shell.Prefs.AlertDesign = Current();

    protected override void ResetPrefs() => Shell.Prefs.AlertDesign = new AlertDesign();

    public override void Load()
    {
        Loading = true;
        var d = Shell.Prefs.ResolveAlertDesign();
        Position.Load(d.Position);
        Style.Load(d.Style);
        Enter.Load(d.Enter);
        Accent.Load(d.AccentColor);
        DurationSeconds = d.DurationSeconds;
        ImageSize = d.ImageSize;
        ShowGifts = d.ShowGifts;
        ShowFollows = d.ShowFollows;
        MinDiamonds = d.MinDiamonds;
        BigDiamonds = d.BigDiamonds;
        GiftText = d.GiftText;
        FollowText = d.FollowText;
        Sound = d.Sound;
        Volume = d.Volume;
        LoadTransparency(d.Opacity, d.BackgroundOpacity);
        Loading = false;
        RefreshPreview();
    }

    public override void RefreshPreview() => Look = new AlertLook(Current(), Shell.Prefs, 1.5, NextVersion());

    /// <summary>Lanza una alerta de prueba en la vista previa, en OBS y en la ventana.</summary>
    [RelayCommand]
    private void TestAlert(string? kind)
    {
        var gifts = (Shell.Gifts?.Models ?? []).Where(g => g.HasImage).ToList();
        var big = kind == "big";
        var gift = big
            ? gifts.OrderByDescending(g => g.Diamonds ?? 0).FirstOrDefault()
            : gifts.OrderBy(g => g.Diamonds ?? int.MaxValue).FirstOrDefault();
        AlertRequest request = kind == "follow"
            ? AlertRequest.Create("follow", Loc.T("sample.new_follower"), "", 1, null, null)
            : AlertRequest.Create("gift", big ? "SuperFan" : Loc.T("sample.viewer"), gift?.OverlayLabel ?? (big ? Loc.T("sample.gift_big") : Loc.T("sample.gift")),
                big ? 5 : 3, gift?.ResolvedImagePath, big ? Math.Max(Current().BigDiamonds, gift?.Diamonds ?? 0) : gift?.Diamonds ?? 1);
        Test = request;
        Shell.Overlays.PushAlert(request.Kind, request.User, request.Title, request.Count, request.ImagePath, request.Diamonds);
    }

    [RelayCommand]
    private void ApplyPreset(string? preset) => Batch(() =>
    {
        switch (preset)
        {
            case "clasica":
                Position.Load(AlertDesign.PositionTop); Style.Load(AlertDesign.StyleBanner); Enter.Load(AlertDesign.EnterDrop);
                DurationSeconds = 6; ImageSize = 84;
                break;
            case "impacto":
                Position.Load(AlertDesign.PositionCenter); Style.Load(AlertDesign.StyleCard); Enter.Load(AlertDesign.EnterPop);
                DurationSeconds = 7; ImageSize = 140;
                break;
            case "discreta":
                Position.Load(AlertDesign.PositionBottom); Style.Load(AlertDesign.StyleMinimal); Enter.Load(AlertDesign.EnterSlide);
                DurationSeconds = 4;
                break;
        }
    });
}
