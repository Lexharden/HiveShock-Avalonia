using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Avalonia.Services;
using HiveShock.Configuration;
using HiveShock.Overlays;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>Un color de acento elegible para el panel de regalos ("" = el del tema).</summary>
public sealed partial class BoardSwatch : ObservableObject
{
    public BoardSwatch(string labelKey, string hex, IBrush brush)
    {
        LabelKey = labelKey;
        Hex = hex;
        Brush = brush;
    }

    public string LabelKey { get; }
    public string Label => Loc.T(LabelKey);
    public string Hex { get; }
    public IBrush Brush { get; }

    [ObservableProperty] private bool _isSelected;
}

/// <summary>Inicio → Panel de regalos: rejilla, rotación y animaciones del overlay de regalos, con vista previa en vivo.</summary>
public sealed partial class StudioViewModel
{
    private bool _loadingBoard;

    /// <summary>Sección visible en Inicio → Overlays: general, gifts, goals, alerts o counter.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OverlaySectionGeneral), nameof(OverlaySectionGifts), nameof(OverlaySectionGoals),
        nameof(OverlaySectionAlerts), nameof(OverlaySectionCounter), nameof(OverlaySectionTwitch))]
    private string _overlaySection = "general";

    /// <summary>Dentro de Twitch: el diseñador de alertas («alerts») o el del panel («board»).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TwitchPaneAlerts), nameof(TwitchPaneBoard))]
    private string _twitchPane = "alerts";

    public bool TwitchPaneAlerts { get => TwitchPane == "alerts"; set { if (value) TwitchPane = "alerts"; } }
    public bool TwitchPaneBoard { get => TwitchPane == "board"; set { if (value) TwitchPane = "board"; } }

    public bool OverlaySectionGeneral { get => OverlaySection == "general"; set { if (value) OverlaySection = "general"; } }
    public bool OverlaySectionGifts { get => OverlaySection == "gifts"; set { if (value) OverlaySection = "gifts"; } }
    public bool OverlaySectionGoals { get => OverlaySection == "goals"; set { if (value) OverlaySection = "goals"; } }
    public bool OverlaySectionAlerts { get => OverlaySection == "alerts"; set { if (value) OverlaySection = "alerts"; } }
    public bool OverlaySectionCounter { get => OverlaySection == "counter"; set { if (value) OverlaySection = "counter"; } }
    public bool OverlaySectionTwitch { get => OverlaySection == "twitch"; set { if (value) OverlaySection = "twitch"; } }

    /// <summary>Diseñadores de los demás overlays (Inicio → Overlays).</summary>
    public CounterDesignerViewModel CounterDesigner { get; }
    public GoalDesignerViewModel GoalDesigner { get; }
    public AlertDesignerViewModel AlertDesigner { get; }
    public TwitchAlertDesignerViewModel TwitchAlertDesigner { get; }
    public TwitchBoardDesignerViewModel TwitchBoardDesigner { get; }

    /// <summary>Opacidad del panel de regalos y de su fondo.</summary>
    public OpacitySettings BoardTransparency { get; } = new();
    private int _previewVersion;

    [ObservableProperty] private double _boardColumns = 3;
    [ObservableProperty] private double _boardRows = 2;
    [ObservableProperty] private string _boardCardStyle = GiftBoard.StyleTile;
    [ObservableProperty] private double _boardImageSize = 64;
    [ObservableProperty] private double _boardGap = 10;
    [ObservableProperty] private double _boardCornerRadius = 14;
    [ObservableProperty] private bool _boardShowNames = true;
    [ObservableProperty] private bool _boardShowDiamonds = true;
    [ObservableProperty] private int _boardSortIndex;
    [ObservableProperty] private bool _boardRotate = true;
    [ObservableProperty] private string _boardRotateMode = GiftBoard.RotatePage;
    [ObservableProperty] private double _boardRotateSeconds = 6;
    [ObservableProperty] private string _boardTransition = GiftBoard.TransitionFade;
    [ObservableProperty] private double _boardTransitionMs = 600;
    [ObservableProperty] private bool _boardStagger = true;
    [ObservableProperty] private bool _boardIdleFloat = true;
    [ObservableProperty] private string _boardHitEffect = GiftBoard.HitPulse;
    [ObservableProperty] private bool _boardJumpToHit = true;
    [ObservableProperty] private bool _boardShowProgress = true;
    [ObservableProperty] private string _boardAccentColor = "";
    [ObservableProperty] private GiftBoardPreview? _boardPreview;
    [ObservableProperty] private GiftBoardHitRequest? _boardPreviewHit;
    [ObservableProperty] private string _boardSummary = "";

    /// <summary>Orden de los regalos en el panel; mismo orden que <see cref="BoardSortIndex"/>.</summary>
    public IReadOnlyList<string> BoardSortChoices =>
    [
        Loc.T("board.sort_manual"), Loc.T("board.sort_cheap"), Loc.T("board.sort_expensive"), Loc.T("board.sort_name"),
    ];

    private static readonly string[] SortKeys =
        [GiftBoard.SortManual, GiftBoard.SortCheap, GiftBoard.SortExpensive, GiftBoard.SortName];

    public ObservableCollection<BoardSwatch> BoardAccentOptions { get; } =
    [
        new("color.theme", "", Brush.Parse("#EBA00A")),
        new("color.pink", "#FF4F9A", Brush.Parse("#FF4F9A")),
        new("color.cyan", "#25D9F5", Brush.Parse("#25D9F5")),
        new("color.lime", "#7BE35A", Brush.Parse("#7BE35A")),
        new("color.purple", "#A46BFF", Brush.Parse("#A46BFF")),
        new("color.red", "#FF5A4F", Brush.Parse("#FF5A4F")),
        new("color.white", "#F7F7F7", Brush.Parse("#F7F7F7")),
    ];

    // Grupos de opciones como RadioButton (chips): un bool por valor.
    public bool BoardStyleTile { get => BoardCardStyle == GiftBoard.StyleTile; set { if (value) BoardCardStyle = GiftBoard.StyleTile; } }
    public bool BoardStyleRow { get => BoardCardStyle == GiftBoard.StyleRow; set { if (value) BoardCardStyle = GiftBoard.StyleRow; } }
    public bool BoardStyleIcon { get => BoardCardStyle == GiftBoard.StyleIcon; set { if (value) BoardCardStyle = GiftBoard.StyleIcon; } }
    public bool BoardModePage { get => BoardRotateMode == GiftBoard.RotatePage; set { if (value) BoardRotateMode = GiftBoard.RotatePage; } }
    public bool BoardModeSlot { get => BoardRotateMode == GiftBoard.RotateSlot; set { if (value) BoardRotateMode = GiftBoard.RotateSlot; } }
    public bool BoardTransitionFade { get => BoardTransition == GiftBoard.TransitionFade; set { if (value) BoardTransition = GiftBoard.TransitionFade; } }
    public bool BoardTransitionSlide { get => BoardTransition == GiftBoard.TransitionSlide; set { if (value) BoardTransition = GiftBoard.TransitionSlide; } }
    public bool BoardTransitionZoom { get => BoardTransition == GiftBoard.TransitionZoom; set { if (value) BoardTransition = GiftBoard.TransitionZoom; } }
    public bool BoardTransitionFlip { get => BoardTransition == GiftBoard.TransitionFlip; set { if (value) BoardTransition = GiftBoard.TransitionFlip; } }
    public bool BoardTransitionNone { get => BoardTransition == GiftBoard.TransitionNone; set { if (value) BoardTransition = GiftBoard.TransitionNone; } }
    public bool BoardHitPulse { get => BoardHitEffect == GiftBoard.HitPulse; set { if (value) BoardHitEffect = GiftBoard.HitPulse; } }
    public bool BoardHitGlow { get => BoardHitEffect == GiftBoard.HitGlow; set { if (value) BoardHitEffect = GiftBoard.HitGlow; } }
    public bool BoardHitShake { get => BoardHitEffect == GiftBoard.HitShake; set { if (value) BoardHitEffect = GiftBoard.HitShake; } }
    public bool BoardHitNone { get => BoardHitEffect == GiftBoard.HitNone; set { if (value) BoardHitEffect = GiftBoard.HitNone; } }

    public bool BoardHasTransition => BoardTransition != GiftBoard.TransitionNone;

    private void LoadGiftBoardPrefs()
    {
        _loadingBoard = true;
        var b = _shell.Prefs.ResolveGiftBoard();
        BoardColumns = b.Columns;
        BoardRows = b.Rows;
        BoardCardStyle = b.CardStyle;
        BoardImageSize = b.ImageSize;
        BoardGap = b.Gap;
        BoardCornerRadius = b.CornerRadius;
        BoardShowNames = b.ShowNames;
        BoardShowDiamonds = b.ShowDiamonds;
        BoardSortIndex = Math.Max(0, Array.IndexOf(SortKeys, b.Sort));
        BoardRotate = b.Rotate;
        BoardRotateMode = b.RotateMode;
        BoardRotateSeconds = b.RotateSeconds;
        BoardTransition = b.Transition;
        BoardTransitionMs = b.TransitionMs;
        BoardStagger = b.Stagger;
        BoardIdleFloat = b.IdleFloat;
        BoardHitEffect = b.HitEffect;
        BoardJumpToHit = b.JumpToHit;
        BoardShowProgress = b.ShowProgress;
        BoardAccentColor = b.AccentColor;
        BoardTransparency.Load(b.Opacity, b.BackgroundOpacity, OverlayLook.BackgroundOpacity(_shell.Prefs));
        _loadingBoard = false;
        NotifyBoardChoices();
        RefreshBoardPreview();
    }

    private GiftBoardSettings CurrentBoard() => new GiftBoardSettings
    {
        Columns = (int)Math.Round(BoardColumns),
        Rows = (int)Math.Round(BoardRows),
        CardStyle = BoardCardStyle,
        ImageSize = BoardImageSize,
        Gap = BoardGap,
        CornerRadius = BoardCornerRadius,
        ShowNames = BoardShowNames,
        ShowDiamonds = BoardShowDiamonds,
        Sort = SortKeys[Math.Clamp(BoardSortIndex, 0, SortKeys.Length - 1)],
        Rotate = BoardRotate,
        RotateMode = BoardRotateMode,
        RotateSeconds = BoardRotateSeconds,
        Transition = BoardTransition,
        TransitionMs = (int)Math.Round(BoardTransitionMs),
        Stagger = BoardStagger,
        IdleFloat = BoardIdleFloat,
        HitEffect = BoardHitEffect,
        JumpToHit = BoardJumpToHit,
        ShowProgress = BoardShowProgress,
        AccentColor = BoardAccentColor,
        Opacity = BoardTransparency.OpacityValue,
        BackgroundOpacity = BoardTransparency.BackgroundValue,
    }.Normalized();

    private void PersistBoard()
    {
        NotifyBoardChoices();
        if (_loadingBoard || _loading)
        {
            return;
        }

        _shell.Prefs.GiftBoard = CurrentBoard();
        _shell.Prefs.Save();
        _shell.Overlays.RefreshGiftBoard(_shell.Prefs, _shell.Gifts.Models);
        RefreshBoardPreview();
    }

    /// <summary>Rehace todas las vistas previas de overlays (regalos, metas, alertas y contador).</summary>
    public void RefreshOverlayPreviews()
    {
        RefreshBoardPreview();
        GoalDesigner.RefreshPreview();
        AlertDesigner.RefreshPreview();
        CounterDesigner.RefreshPreview();
        TwitchAlertDesigner.RefreshPreview();
        TwitchBoardDesigner.RefreshPreview();
    }

    /// <summary>Vuelve a dibujar la vista previa (regalos, distribución o aspecto cambiaron).</summary>
    public void RefreshBoardPreview()
    {
        var settings = CurrentBoard();
        // Gifts se crea después de Inicio: en el primer arranque aún no hay lista.
        var all = _shell.Gifts?.Models.ToList() ?? [];
        var onStream = all.Where(g => g.Overlay).ToList();

        // Sin regalos marcados se enseñan unos de muestra para que se vea el efecto de cada ajuste.
        var sample = onStream.Count > 0
            ? onStream
            : all.Where(g => g.HasImage).Take(10).Select(g => new EditableGift
            {
                Gift = g.Gift, Id = g.Id, Also = g.Also, Diamonds = g.Diamonds, Image = g.Image,
                OverlayText = g.OverlayText, Overlay = true,
            }).ToList();

        var items = GiftBoard.Arrange(sample, settings);
        BoardPreview = new GiftBoardPreview(items, settings, _shell.Prefs, 1.5, ++_previewVersion);

        var pages = GiftBoard.PageCount(items.Count, settings);
        var slots = GiftBoard.SlotCount(items.Count, settings);
        BoardSummary = items.Count == 0
            ? Loc.T("board.summary_empty")
            : (onStream.Count == 0 ? Loc.T("board.summary_sample") + " " : "") +
              Loc.Instance.Plural("board.summary_gifts", items.Count, slots) +
              (pages > 1
                  ? settings.RotateMode == GiftBoard.RotateSlot
                      ? Loc.T("board.summary_rotate_slot", settings.RotateSeconds)
                      : Loc.T("board.summary_rotate_pages", pages, settings.RotateSeconds)
                  : "");
    }

    private void NotifyBoardChoices()
    {
        OnPropertyChanged(nameof(BoardStyleTile));
        OnPropertyChanged(nameof(BoardStyleRow));
        OnPropertyChanged(nameof(BoardStyleIcon));
        OnPropertyChanged(nameof(BoardModePage));
        OnPropertyChanged(nameof(BoardModeSlot));
        OnPropertyChanged(nameof(BoardTransitionFade));
        OnPropertyChanged(nameof(BoardTransitionSlide));
        OnPropertyChanged(nameof(BoardTransitionZoom));
        OnPropertyChanged(nameof(BoardTransitionFlip));
        OnPropertyChanged(nameof(BoardTransitionNone));
        OnPropertyChanged(nameof(BoardHitPulse));
        OnPropertyChanged(nameof(BoardHitGlow));
        OnPropertyChanged(nameof(BoardHitShake));
        OnPropertyChanged(nameof(BoardHitNone));
        OnPropertyChanged(nameof(BoardHasTransition));
        foreach (var swatch in BoardAccentOptions)
        {
            swatch.IsSelected = string.Equals(swatch.Hex, BoardAccentColor, StringComparison.OrdinalIgnoreCase);
        }
    }

    partial void OnBoardColumnsChanged(double value) => PersistBoard();
    partial void OnBoardRowsChanged(double value) => PersistBoard();
    partial void OnBoardCardStyleChanged(string value) => PersistBoard();
    partial void OnBoardImageSizeChanged(double value) => PersistBoard();
    partial void OnBoardGapChanged(double value) => PersistBoard();
    partial void OnBoardCornerRadiusChanged(double value) => PersistBoard();
    partial void OnBoardShowNamesChanged(bool value) => PersistBoard();
    partial void OnBoardShowDiamondsChanged(bool value) => PersistBoard();
    partial void OnBoardSortIndexChanged(int value) => PersistBoard();
    partial void OnBoardRotateChanged(bool value) => PersistBoard();
    partial void OnBoardRotateModeChanged(string value) => PersistBoard();
    partial void OnBoardRotateSecondsChanged(double value) => PersistBoard();
    partial void OnBoardTransitionChanged(string value) => PersistBoard();
    partial void OnBoardTransitionMsChanged(double value) => PersistBoard();
    partial void OnBoardStaggerChanged(bool value) => PersistBoard();
    partial void OnBoardIdleFloatChanged(bool value) => PersistBoard();
    partial void OnBoardHitEffectChanged(string value) => PersistBoard();
    partial void OnBoardJumpToHitChanged(bool value) => PersistBoard();
    partial void OnBoardShowProgressChanged(bool value) => PersistBoard();
    partial void OnBoardAccentColorChanged(string value) => PersistBoard();

    [RelayCommand]
    private void SetBoardAccent(string? hex) => BoardAccentColor = hex ?? "";

    /// <summary>Plantillas rápidas: un punto de partida que luego se puede retocar.</summary>
    [RelayCommand]
    private void ApplyBoardPreset(string? preset)
    {
        _loadingBoard = true;
        switch (preset)
        {
            case "vitrina": // Rejilla grande, páginas que se desvanecen en cascada.
                BoardColumns = 4; BoardRows = 2; BoardCardStyle = GiftBoard.StyleTile; BoardImageSize = 72;
                BoardRotate = true; BoardRotateMode = GiftBoard.RotatePage; BoardRotateSeconds = 7;
                BoardTransition = GiftBoard.TransitionFade; BoardTransitionMs = 700; BoardStagger = true;
                BoardIdleFloat = true; BoardShowNames = true; BoardShowDiamonds = true;
                break;
            case "barra": // Una fila fina para el borde inferior; las tarjetas se turnan de una en una.
                BoardColumns = 6; BoardRows = 1; BoardCardStyle = GiftBoard.StyleRow; BoardImageSize = 40;
                BoardRotate = true; BoardRotateMode = GiftBoard.RotateSlot; BoardRotateSeconds = 3;
                BoardTransition = GiftBoard.TransitionFlip; BoardTransitionMs = 500; BoardStagger = false;
                BoardIdleFloat = false; BoardShowNames = true; BoardShowDiamonds = true;
                break;
            case "columna": // Lista vertical para un lateral.
                BoardColumns = 1; BoardRows = 5; BoardCardStyle = GiftBoard.StyleRow; BoardImageSize = 48;
                BoardRotate = true; BoardRotateMode = GiftBoard.RotatePage; BoardRotateSeconds = 6;
                BoardTransition = GiftBoard.TransitionSlide; BoardTransitionMs = 550; BoardStagger = true;
                BoardIdleFloat = true; BoardShowNames = true; BoardShowDiamonds = true;
                break;
            case "iconos": // Solo imágenes, compacto y con zoom.
                BoardColumns = 5; BoardRows = 2; BoardCardStyle = GiftBoard.StyleIcon; BoardImageSize = 56;
                BoardRotate = true; BoardRotateMode = GiftBoard.RotateSlot; BoardRotateSeconds = 2.5;
                BoardTransition = GiftBoard.TransitionZoom; BoardTransitionMs = 450; BoardStagger = false;
                BoardIdleFloat = true; BoardShowNames = false; BoardShowDiamonds = true;
                break;
        }

        _loadingBoard = false;
        PersistBoard();
    }

    [RelayCommand]
    private void ResetGiftBoard()
    {
        _shell.Prefs.GiftBoard = new GiftBoardSettings();
        LoadGiftBoardPrefs();
        PersistBoard();
    }

    /// <summary>Simula que llega un regalo del panel: se resalta en la vista previa, en la ventana y en OBS.</summary>
    [RelayCommand]
    private void TestBoardHit()
    {
        var items = BoardPreview?.Items ?? [];
        if (items.Count == 0)
        {
            return;
        }

        var gift = items[Random.Shared.Next(items.Count)];
        BoardPreviewHit = new GiftBoardHitRequest(gift.Name, gift.Id, Guid.NewGuid());
        _shell.Overlays.HighlightGift(gift.Name, gift.Id);
    }
}
