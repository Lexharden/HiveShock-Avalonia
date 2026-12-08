using Avalonia;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Avalonia.Services;
using HiveShock.Avalonia.Themes;
using HiveShock.Hosting;
using HiveShock.Logging;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

public sealed partial class MainViewModel : ViewModelBase, IAsyncDisposable
{
    private const int MaxLogLines = 500;
    private const int MaxActivity = 40;

    /// <summary>Cada cuánto se repinta el log como mucho: con spam de likes o chat llegan cientos de líneas por segundo.</summary>
    private static readonly TimeSpan LogFlushInterval = TimeSpan.FromMilliseconds(100);

    private readonly Queue<string> _logLines = new();
    private readonly Queue<(DateTime Timestamp, ActivityEvent Event)> _activityLines = new();
    private readonly System.Collections.Concurrent.ConcurrentQueue<LogEntry> _incomingLog = new();
    private readonly DispatcherTimer _logTimer;
    private int _logFlushScheduled;
    private bool _closing;
    /// <summary>True cuando TikTok / puerto de pruebas ya respondió (no solo el host arrancó).</summary>
    private bool _sessionReady;

    public MainViewModel(DialogService dialogs, OverlayService overlays)
    {
        Dialogs = dialogs;
        Overlays = overlays;
        _logTimer = new DispatcherTimer { Interval = LogFlushInterval };
        _logTimer.Tick += (_, _) =>
        {
            _logTimer.Stop();
            FlushLog();
        };
        Runtime = BridgeRuntime.Create();
        Prefs = UiPreferences.Load();
        if (Application.Current != null)
        {
            ThemeManager.Apply(Application.Current, Prefs.ResolveTheme(), Prefs.FollowsSystem);
        }

        EffectChoices = [];
        ReloadEffectChoices();

        Studio = new StudioViewModel(this);
        Gifts = new GiftsViewModel(this);
        // Inicio se crea antes que la lista de regalos: sus vistas previas de overlays se rehacen ahora.
        Studio.RefreshOverlayPreviews();
        Events = new EventsViewModel(this);
        Catalog = new CatalogViewModel(this);
        Goals = new GoalsViewModel(this);
        ProfileEditor = new ProfileEditorViewModel(this);
        TikTok = new TikTokViewModel(this);
        Twitch = new TwitchViewModel(this);
        Moderation = new ModerationViewModel(this);
        SystemFx = new SystemEffectsViewModel(this);
        KeyMacros = new KeyMacrosViewModel(this);
        Help = new HelpViewModel();
        About = new AboutViewModel();
        Updates = new UpdatesViewModel(this);
        Events.LoadFromEditor(Gifts.Editor);
        Goals.LoadFromEditor(Gifts.Editor);

        CurrentPage = Studio;
        CurrentPageKey = "studio";
        DetailLogOpen = Prefs.DetailLogOpen;
        ActivityPanelOpen = Prefs.ActivityPanelOpen;
        ActivityPanelWidth = Math.Clamp(Prefs.ActivityPanelWidth, MinActivityPanelWidth, MaxActivityPanelWidth);
        NavExpanded = Prefs.NavExpanded;
        CloseToTray = Prefs.CloseToTray;
        Tutorial = new TutorialViewModel(this);
        SelectedThemeId = Prefs.Theme is "dark" or "light" ? Prefs.Theme : "system";

        Overlays.GiftLookup = key => Runtime.Catalog.FindByKey(key) is { } gift
            ? new GoalGiftInfo(gift.PrimaryName is { Length: > 0 } n ? n : gift.DisplayName, gift.ImagePath)
            : null;
        Overlays.AttachFeed(key => Runtime.Catalog.FindByKey(key) is { } found
            ? new HiveShock.Overlays.OverlayGiftRef(found.PrimaryName is { Length: > 0 } n ? n : found.DisplayName, found.ImagePath)
            : null);
        Overlays.TwitchMenuSource = Runtime.TwitchMenu;
        Runtime.RulesChanged += OnRulesChanged;
        Runtime.ProfileChanged += OnRulesChanged;
        Overlays.StartWeb(Prefs);
        Studio.RefreshWebStatus();
        Overlays.PublishWeb(Prefs, Runtime.DeathCounter, Gifts.Models, Runtime.Goals.Snapshots());
        Runtime.Overlay.AlertRaised += OnOverlayAlert;
        Runtime.Overlay.TwitchRaised += OnOverlayTwitch;
        Overlays.TwitchAlertsClosedByUser += () =>
        {
            Studio.ShowTwitchAlertsOnStream = false;
        };
        Overlays.TwitchBoardClosedByUser += () =>
        {
            Studio.ShowTwitchBoardOnStream = false;
        };
        Overlays.CounterClosedByUser += () =>
        {
            Studio.ShowCounterOnStream = false;
        };
        Overlays.GiftsClosedByUser += () =>
        {
            Studio.ShowGiftsOnStream = false;
        };
        Overlays.GoalsClosedByUser += () =>
        {
            Studio.ShowGoalsOnStream = false;
        };
        Overlays.AlertsClosedByUser += () =>
        {
            Studio.ShowAlertsOnStream = false;
        };

        Runtime.DeathsChanged += (_, _) => Dispatch(() =>
        {
            Studio.PersistDeath();
            Studio.RefreshCounter();
        });
        Runtime.Goals.Changed += (_, _) => Dispatch(() =>
        {
            Overlays.RefreshGoals(Runtime.Goals.Snapshots(), Prefs);
        });
        Runtime.Overlay.GiftReceived += OnOverlayGift;
        Runtime.Ports.Changed += OnPortsChanged;
        ViewerEffectsPaused = Runtime.Guard.IsPaused;
        Runtime.Guard.PausedChanged += OnViewerPauseChanged;
        BridgeLog.Logged += OnLogged;
        BridgeLog.Init();
        BridgeLog.Info($"HiveShock listo · perfil {Runtime.Profile.DisplayName}");
        RefreshStatus();
    }

    public BridgeRuntime Runtime { get; }
    public UiPreferences Prefs { get; }

    /// <summary>Lo que muestra el cronómetro en pantalla (reloj oficial o local).</summary>
    public DialogService Dialogs { get; }
    public OverlayService Overlays { get; }

    public StudioViewModel Studio { get; }

    /// <summary>Tutorial guiado (primera vez y desde Ayuda/Preferencias).</summary>
    public TutorialViewModel Tutorial { get; }

    /// <summary>Aviso «… eliminado · Deshacer» tras borrar en cualquier lista.</summary>
    public UndoBarViewModel Undo { get; } = new();

    /// <summary>Botón «Novedades» (Ayuda, Acerca de): las notas de la versión instalada.</summary>
    [RelayCommand]
    private Task ShowWhatsNewAsync()
    {
        var entries = WhatsNew.ForVersion(About.Version);
        return Dialogs.ShowWhatsNewAsync(entries, Loc.T("shell.whats_new_title", About.Version), Subtitle(entries));
    }

    /// <summary>
    /// Al abrir la ventana: primero las novedades si se acaba de actualizar (una sola vez);
    /// después el tutorial si nunca se vio. Así no se pisan.
    /// </summary>
    public async Task ShowStartupGuidesAsync()
    {
        var pending = WhatsNew.TakePendingOnStartup(Prefs, About.Version);
        if (pending.Count > 0)
        {
            await Dialogs.ShowWhatsNewAsync(pending, Loc.T("shell.whats_new_title", About.Version), Subtitle(pending));
        }

        Tutorial.StartIfFirstRun();
    }

    private static string? Subtitle(IReadOnlyList<HiveShock.Updates.ChangelogEntry> entries) =>
        entries.Count switch
        {
            0 => Loc.T("shell.whats_new_empty"),
            1 => entries[0].DateText.Length > 0 ? Loc.T("shell.whats_new_published", entries[0].DateText) : null,
            _ => Loc.T("shell.whats_new_many", entries.Count),
        };

    /// <summary>Ya empezó el cierre real (ShutdownAsync): la X o un Close() ya no deben esconder la ventana.</summary>
    public bool IsShuttingDown => _closing;
    public GiftsViewModel Gifts { get; }
    public CatalogViewModel Catalog { get; }
    public EventsViewModel Events { get; }
    public GoalsViewModel Goals { get; }
    public ProfileEditorViewModel ProfileEditor { get; }
    public TikTokViewModel TikTok { get; }
    public TwitchViewModel Twitch { get; }
    public ModerationViewModel Moderation { get; }

    /// <summary>Efectos del sistema (reiniciar el equipo): ajustes en Moderación y aviso de cuenta atrás en la ventana.</summary>
    public SystemEffectsViewModel SystemFx { get; }
    public KeyMacrosViewModel KeyMacros { get; }
    public HelpViewModel Help { get; }
    public AboutViewModel About { get; }
    public UpdatesViewModel Updates { get; }

    public System.Collections.ObjectModel.ObservableCollection<EffectChoice> EffectChoices { get; }

    /// <summary>Opciones de tema (la etiqueta sigue al idioma sin cambiar la instancia elegida).</summary>
    public IReadOnlyList<LocalizedOption> ThemeOptions { get; } =
    [
        new("system", "shell.theme_system"),
        new("dark", "shell.theme_dark"),
        new("light", "shell.theme_light"),
    ];

    /// <summary>Idiomas de la interfaz (Preferencias). Cambiar uno traduce la app al momento y lo recuerda.</summary>
    public IReadOnlyList<HiveShock.Localization.LanguageInfo> LanguageOptions => Languages.All;

    public HiveShock.Localization.LanguageInfo SelectedLanguage
    {
        get => Loc.Instance.Language;
        set
        {
            if (value != null && !ReferenceEquals(value, Loc.Instance.Language))
            {
                LanguageStore.Choose(value);
            }
        }
    }

    /// <summary>
    /// Cambió el idioma: textos de estado y, cuando todos los ViewModels ya rehicieron los suyos, la página abierta se
    /// vuelve a crear para que sus listas y etiquetas salgan en el idioma nuevo.
    /// </summary>
    public override void OnLanguageChanged()
    {
        if (_activityLines.Count == 0)
        {
            LastActivityLine = Loc.T("shell.no_activity_line");
            ActivityText = Loc.T("shell.no_activity_text");
        }
        else
        {
            // Las líneas se guardan como eventos: el panel entero se vuelve a decir en el idioma nuevo.
            RenderActivity();
            LastActivityLine = ActivityCopy.ToViewerLine(_activityLines.Last().Event);
        }

        RefreshStatus();

        // Nombres de los efectos (los del perfil se traducen): en su sitio, para no perder lo elegido en los selectores.
        foreach (var choice in EffectChoices)
        {
            choice.Display = Runtime.Effects.Describe(choice.Id);
        }

        base.OnLanguageChanged();
        Dispatcher.UIThread.Post(() =>
        {
            var page = CurrentPage;
            CurrentPage = null;
            CurrentPage = page;
        }, DispatcherPriority.Background);
    }

    public LocalizedOption? SelectedTheme
    {
        get => ThemeOptions.FirstOrDefault(t => t.Id == SelectedThemeId) ?? ThemeOptions[0];
        set
        {
            if (value != null && value.Id != SelectedThemeId)
            {
                SelectedThemeId = value.Id;
            }
        }
    }

    [ObservableProperty] private object? _currentPage;
    [ObservableProperty] private string _currentPageKey = "studio";
    [ObservableProperty] private string _statusText = Loc.T("shell.status_ready");
    [ObservableProperty] private string _statusTone = "idle";
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _detailLogOpen;
    [ObservableProperty] private bool _activityPanelOpen;
    [ObservableProperty] private double _activityPanelWidth = 340;
    [ObservableProperty] private string _lastActivityLine = Loc.T("shell.no_activity_line");

    [ObservableProperty] private string _activityText = Loc.T("shell.no_activity_text");
    [ObservableProperty] private string _detailLogText = "";
    [ObservableProperty] private string _selectedThemeId = "system";
    [ObservableProperty] private bool _navExpanded = true;
    [ObservableProperty] private bool _viewerEffectsPaused;
    /// <summary>La X deja HiveShock en la bandeja (Preferencias). Se guarda en <see cref="UiPreferences.CloseToTray"/>.</summary>
    [ObservableProperty] private bool _closeToTray = true;

    public string PauseButtonText => ViewerEffectsPaused ? Loc.T("shell.pause_button_paused") : Loc.T("shell.pause_button");

    /// <summary>Texto corto del botón de pausa de la barra de título (el icono ya indica el estado).</summary>
    public string PauseShortText => ViewerEffectsPaused ? Loc.T("shell.pause_short_paused") : Loc.T("shell.pause_short");

    public bool IsStudioNav => CurrentPageKey == "studio";
    public bool IsTikTokNav => CurrentPageKey is "tiktok" or "gifts" or "catalog";
    public bool IsTwitchNav => CurrentPageKey == "twitch";
    public bool IsModerationNav => CurrentPageKey == "moderacion";
    public bool IsKeyMacrosNav => CurrentPageKey == "teclas";
    public bool IsHelpNav => CurrentPageKey == "help";
    public bool IsAboutNav => CurrentPageKey == "about";
    public bool IsUpdatesNav => CurrentPageKey == "updates";
    public bool CanInteract => !IsBusy;
    public bool StatusDotVisible => StatusTone is "connecting" or "ok" or "live";
    public bool IsToneIdle => StatusTone == "idle";
    public bool IsToneConnecting => StatusTone == "connecting";
    public bool IsToneOk => StatusTone == "ok";
    public bool IsToneLive => StatusTone == "live";
    public bool StatusOn => StatusTone is "connecting" or "ok" or "live";
    public bool NavCollapsed => !NavExpanded;
    public double SidebarWidth => NavExpanded ? 220 : 64;
    public string NavToggleTip => NavExpanded ? Loc.T("shell.nav_hide") : Loc.T("shell.nav_show");

    public void Attach()
    {
        Updates.Start();
        if (Prefs.DeathOverlayEnabled)
        {
            Overlays.ShowCounter(Runtime.DeathCounter, Prefs.ResolveOverlayTitle(), Prefs);
        }

        if (Prefs.GiftOverlayEnabled)
        {
            Overlays.ShowGifts(Gifts.Models, Prefs);
        }

        if (Prefs.GoalOverlayEnabled)
        {
            Overlays.ShowGoals(Runtime.Goals.Snapshots(), Prefs);
        }

        if (Prefs.AlertOverlayEnabled)
        {
            Overlays.ShowAlerts(Prefs);
        }

        if (Prefs.TwitchAlertOverlayEnabled)
        {
            Overlays.ShowTwitchAlerts(Prefs);
        }

        if (Prefs.TwitchBoardOverlayEnabled)
        {
            Overlays.ShowTwitchBoard(Prefs);
        }
    }

    public void ReloadEffectChoices()
    {
        EffectChoices.Clear();
        foreach (var (id, label) in Runtime.Effects.ListEntries())
        {
            EffectChoices.Add(new EffectChoice(id, label));
        }

        Events?.RefreshBroken();
    }

    /// <summary>
    /// Pone al día la lista de efectos tras editar macros sin vaciarla: los selectores de regalos y comandos
    /// no deben perder lo que ya tenían elegido.
    /// </summary>
    public void SyncEffectChoices()
    {
        var entries = Runtime.Effects.ListEntries();
        var wanted = entries.Select(e => e.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = EffectChoices.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(EffectChoices[i].Id))
            {
                EffectChoices.RemoveAt(i);
            }
        }

        var have = EffectChoices.Select(e => e.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, label) in entries.Where(e => !have.Contains(e.Id)))
        {
            EffectChoices.Add(new EffectChoice(id, label));
        }


        Events?.RefreshBroken();
    }

    /// <summary>
    /// Guarda lo que haya pendiente en todos los editores (regalos, comandos, metas, teclas…) antes de
    /// recargar algo desde disco. False si algo no se pudo guardar: entonces NO se debe recargar, o se perdería.
    /// </summary>
    public bool FlushPendingEdits(string? warnTitle = null)
    {
        if (AutoSaver.FlushAll(out var error))
        {
            return true;
        }

        BridgeLog.Warn($"Cambios sin guardar: {error}");
        if (warnTitle != null)
        {
            Dialogs.Warn(warnTitle, Loc.T("shell.unsaved_blocked", error));
        }

        return false;
    }

    /// <summary>Perfil activo, siempre visible en la barra superior para no confundir a qué perfil pertenece lo que editas.</summary>
    public string ActiveProfileText => Loc.T("shell.active_profile", Runtime.Profile.ShortDisplayName);

    /// <summary>Nombre corto del perfil activo (píldora de la barra de título).</summary>
    public string ActiveProfileName => Runtime.Profile.ShortDisplayName;

    public void OnProfileChanged()
    {
        OnPropertyChanged(nameof(ActiveProfileText));
        OnPropertyChanged(nameof(ActiveProfileName));
        ReloadEffectChoices();
        KeyMacros.Load();
        Studio.RefreshProfiles();
        Gifts.Load();
        Catalog.Load();
        Events.NotifyEffects();
        Goals.NotifyEffects();
        ProfileEditor.Load();
        Studio.RefreshStats();
        Overlays.RefreshGifts(Gifts.Models);
        Overlays.RefreshGoals(Runtime.Goals.Snapshots(), Prefs);
        Overlays.Feed?.SetCounter(Prefs.ResolveOverlayTitle(), Runtime.DeathCounter.Value);
    }

    public void RefreshStatus()
    {
        IsRunning = Runtime.IsRunning;
        if (!Runtime.IsRunning)
        {
            _sessionReady = false;
            StatusText = Loc.T("shell.status_ready");
            StatusTone = "idle";
        }
        else if (!_sessionReady &&
                 Runtime.ActiveMode is BridgeRunMode.Live or BridgeRunMode.Capture)
        {
            StatusText = Loc.T("shell.status_connecting");
            StatusTone = "connecting";
        }
        else
        {
            (StatusText, StatusTone) = Runtime.ActiveMode switch
            {
                BridgeRunMode.Capture => (Loc.T("shell.status_capturing"), "ok"),
                BridgeRunMode.Sdk => (Loc.T("shell.status_testing"), "ok"),
                _ => (string.IsNullOrWhiteSpace(Runtime.Ports.StatusSummary())
                    ? Loc.T("shell.status_live")
                    : Runtime.Ports.StatusSummary(), "live"),
            };
        }

        Studio.OnRunningChanged();
        Studio.RefreshStats();
    }

    partial void OnStatusToneChanged(string value)
    {
        OnPropertyChanged(nameof(StatusDotVisible));
        OnPropertyChanged(nameof(IsToneIdle));
        OnPropertyChanged(nameof(IsToneConnecting));
        OnPropertyChanged(nameof(IsToneOk));
        OnPropertyChanged(nameof(IsToneLive));
        OnPropertyChanged(nameof(StatusOn));
        Studio.RefreshConnectLabel();
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanInteract));
        Studio.OnRunningChanged();
    }

    partial void OnCurrentPageKeyChanged(string value)
    {
        // Al salir de una página no se queda nada a medias en la cola de guardado.
        FlushPendingEdits();
        OnPropertyChanged(nameof(IsStudioNav));
        OnPropertyChanged(nameof(IsTikTokNav));
        OnPropertyChanged(nameof(IsTwitchNav));
        OnPropertyChanged(nameof(IsModerationNav));
        OnPropertyChanged(nameof(IsKeyMacrosNav));
        OnPropertyChanged(nameof(IsHelpNav));
        OnPropertyChanged(nameof(IsAboutNav));
        OnPropertyChanged(nameof(IsUpdatesNav));
    }

    public async Task ToggleConnectionAsync()
    {
        if (Runtime.IsRunning)
        {
            IsBusy = true;
            StatusText = Loc.T("shell.status_disconnecting");
            StatusTone = "connecting";
            Studio.RefreshConnectLabel();
            try
            {
                await Runtime.StopAsync().ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                // Desconectar cancela el host a propósito.
            }
            finally
            {
                IsBusy = false;
                RefreshStatus();
            }

            return;
        }

        if (!Studio.EnsureChannelSaved())
        {
            return;
        }

        IsBusy = true;
        _sessionReady = false;
        StatusText = Loc.T("shell.status_connecting");
        StatusTone = "connecting";
        ActivityPanelOpen = true;
        Studio.RefreshConnectLabel();
        try
        {
            await Runtime.StartAsync(Studio.SelectedMode).ConfigureAwait(true);
            if (Studio.SelectedMode == BridgeRunMode.Sdk)
            {
                _sessionReady = true;
            }

            _ = WatchRuntimeAsync();
        }
        catch (OperationCanceledException)
        {
            // ignore
        }
        catch (Exception ex)
        {
            Dialogs.Error(Loc.T("shell.connect_error_title"), ex.Message);
        }
        finally
        {
            IsBusy = false;
            RefreshStatus();
        }
    }

    private async Task WatchRuntimeAsync()
    {
        try
        {
            await Runtime.WaitUntilStoppedAsync().ConfigureAwait(true);
        }
        catch
        {
            // ignore
        }

        if (_closing)
        {
            return;
        }

        Dispatch(() =>
        {
            RefreshStatus();
            Catalog.Load();
        });
    }

    public void GoStudio()
    {
        CurrentPage = Studio;
        CurrentPageKey = "studio";
    }

    public void GoTikTok()
    {
        // Solo se relee de disco si lo editado ya quedó guardado: nunca se pisa lo que acabas de escribir.
        if (FlushPendingEdits())
        {
            Gifts.Load();
            Events.LoadFromEditor(Gifts.Editor);
            Goals.LoadFromEditor(Gifts.Editor);
        }

        Catalog.Load();
        ProfileEditor.Load();
        CurrentPage = TikTok;
        CurrentPageKey = "tiktok";
    }

    public void GoTwitch()
    {
        // El editor solo conoce lo ya guardado: si hay cambios pendientes, lo que hay en pantalla manda.
        if (FlushPendingEdits())
        {
            Events.LoadFromEditor(Gifts.Editor);
        }

        CurrentPage = Twitch;
        CurrentPageKey = "twitch";
        Events.EnsureChannelRewards();
    }

    public void GoModeration()
    {
        CurrentPage = Moderation;
        CurrentPageKey = "moderacion";
    }

    public void GoKeyMacros()
    {
        CurrentPage = KeyMacros;
        CurrentPageKey = "teclas";
    }

    public void GoHelp()
    {
        CurrentPage = Help;
        CurrentPageKey = "help";
    }

    public void GoUpdates()
    {
        CurrentPage = Updates;
        CurrentPageKey = "updates";
    }

    /// <summary>La página Actualizaciones avisa de que apareció o desapareció una versión nueva.</summary>
    public void NotifyUpdateBadge()
    {
        OnPropertyChanged(nameof(UpdateBadgeVisible));
        OnPropertyChanged(nameof(UpdateBadgeText));
    }

    public bool UpdateBadgeVisible => Updates.BadgeVisible;
    public string UpdateBadgeText => Updates.BadgeText;

    public void GoAbout()
    {
        CurrentPage = About;
        CurrentPageKey = "about";
    }

    [RelayCommand]
    private void NavStudio() => GoStudio();


    [RelayCommand]
    private void NavTikTok() => GoTikTok();

    [RelayCommand]
    private void NavTwitch() => GoTwitch();

    [RelayCommand]
    private void NavModeration() => GoModeration();

    [RelayCommand]
    private void NavKeyMacros() => GoKeyMacros();

    [RelayCommand]
    private void ToggleViewerEffectsPause() => Runtime.Guard.SetPaused(!Runtime.Guard.IsPaused);

    [RelayCommand]
    private void ToggleNav() => NavExpanded = !NavExpanded;

    [RelayCommand]
    private void NavHelp() => GoHelp();

    [RelayCommand]
    private void NavAbout() => GoAbout();

    [RelayCommand]
    private void NavUpdates() => GoUpdates();

    [RelayCommand]
    private void ClearActivity()
    {
        _activityLines.Clear();
        _logLines.Clear();
        ActivityText = "";
        DetailLogText = "";
        LastActivityLine = Loc.T("shell.no_activity_line");
    }

    [RelayCommand]
    private void ClearLog() => ClearActivity();

    partial void OnViewerEffectsPausedChanged(bool value)
    {
        OnPropertyChanged(nameof(PauseButtonText));
        OnPropertyChanged(nameof(PauseShortText));
    }

    [RelayCommand]
    private void ToggleActivityPanel() => ActivityPanelOpen = !ActivityPanelOpen;

    /// <summary>Ctrl+S: guarda ya todo lo pendiente (regalos, metas, eventos, macros), con o sin autoguardado.</summary>
    [RelayCommand]
    private void SaveAll()
    {
        LastActivityLine = AutoSaver.FlushAll(out var error)
            ? Loc.T("shell.all_saved")
            : Loc.T("shell.save_failed", error);
    }

    private void OnViewerPauseChanged(bool paused) => Dispatch(() => ViewerEffectsPaused = paused);

    partial void OnCloseToTrayChanged(bool value)
    {
        if (Prefs.CloseToTray == value)
        {
            return;
        }

        Prefs.CloseToTray = value;
        // Cambiarlo a mano en Preferencias también cuenta como elección: ya no se vuelve a preguntar.
        Prefs.CloseActionChosen = true;
        Prefs.Save();
    }

    partial void OnNavExpandedChanged(bool value)
    {
        Prefs.NavExpanded = value;
        Prefs.Save();
        OnPropertyChanged(nameof(NavToggleTip));
        OnPropertyChanged(nameof(NavCollapsed));
        OnPropertyChanged(nameof(SidebarWidth));
    }

    partial void OnDetailLogOpenChanged(bool value)
    {
        Prefs.DetailLogOpen = value;
        Prefs.Save();
    }

    partial void OnActivityPanelOpenChanged(bool value)
    {
        Prefs.ActivityPanelOpen = value;
        Prefs.Save();
    }

    public const double MinActivityPanelWidth = 260;
    public const double MaxActivityPanelWidth = 640;

    /// <summary>Arrastra el borde izquierdo del panel lateral de actividad (ver MainWindow.axaml.cs).</summary>
    public void ResizeActivityPanelWidth(double deltaX) =>
        ActivityPanelWidth = Math.Clamp(ActivityPanelWidth - deltaX, MinActivityPanelWidth, MaxActivityPanelWidth);

    /// <summary>Guarda el ancho al soltar el borde (no en cada movimiento del ratón).</summary>
    public void CommitActivityPanelWidth()
    {
        Prefs.ActivityPanelWidth = ActivityPanelWidth;
        Prefs.Save();
    }

    partial void OnSelectedThemeIdChanged(string value)
    {
        Prefs.Theme = value;
        Prefs.Save();
        OnPropertyChanged(nameof(SelectedTheme));
        if (Application.Current != null)
        {
            ThemeManager.Apply(Application.Current, Prefs.ResolveTheme(), Prefs.FollowsSystem);
        }
    }

    private void OnPortsChanged() => Dispatch(() =>
    {
        Studio.RefreshPortCards();
        if (Runtime.IsRunning)
        {
            if (Runtime.Ports.AnyLive())
            {
                _sessionReady = true;
            }

            RefreshStatus();
        }
    });

    /// <summary>Se guardaron las reglas o cambió el juego: la tabla de efectos de Twitch se rehace.</summary>
    private void OnRulesChanged(object? sender, EventArgs e) => Dispatch(Overlays.RefreshTwitchMenu);

    private void OnOverlayGift(object? sender, OverlayGiftHitEventArgs e) =>
        Dispatch(() => Overlays.HighlightGift(e.GiftName, e.GiftId));

    private void OnOverlayAlert(object? sender, OverlayAlertEventArgs e) =>
        Dispatch(() =>
        {
            string? image = null;
            int? diamonds = null;
            if (e.Kind == "gift")
            {
                var mapped = Gifts.Models.FirstOrDefault(g =>
                    (e.GiftId.Length > 0 && string.Equals(g.Id, e.GiftId, StringComparison.OrdinalIgnoreCase)) ||
                    string.Equals(g.Gift, e.Title, StringComparison.OrdinalIgnoreCase));
                var catalog = Runtime.Catalog.FindByKey(e.GiftId.Length > 0 ? e.GiftId : e.Title);
                image = mapped?.ResolvedImagePath ?? catalog?.ImagePath;
                diamonds = mapped?.Diamonds ?? catalog?.Diamonds;
            }

            Overlays.PushAlert(e.Kind, e.User, e.Title, e.Count, image, diamonds);
        });

    /// <summary>
    /// Bits o canje de puntos: alerta de Twitch y, para el panel, suma al registro de la sesión (que se guarda para
    /// que la meta de bits sobreviva a un reinicio).
    /// </summary>
    private void OnOverlayTwitch(object? sender, OverlayTwitchEventArgs e) =>
        Dispatch(() =>
        {
            Overlays.PushTwitch(e.Kind, e.User, e.Amount, e.Title, e.Message, e.Effect);
            RecordTwitch(e.Kind, e.User, e.Amount, e.Title);
        });

    /// <summary>Anota bits o un canje en el panel de Twitch, lo guarda y lo publica.</summary>
    public void RecordTwitch(string kind, string user, int amount, string title)
    {
        var tally = Prefs.ResolveTwitchTally();
        tally = kind == HiveShock.Overlays.TwitchOverlayKinds.Redeem
            ? tally.AddRedeem(user, title, amount)
            : tally.AddCheer(user, amount);
        Prefs.TwitchTally = tally;
        Prefs.Save();
        Overlays.RefreshTwitchTally(tally);
    }

    /// <summary>
    /// Llega desde cualquier hilo. No repinta por cada línea (unir 500 líneas en el hilo de la interfaz cientos de
    /// veces por segundo la frena en pleno directo): las acumula y <see cref="FlushLog"/> las vuelca juntas.
    /// </summary>
    private void OnLogged(LogEntry entry)
    {
        if (_closing)
        {
            return;
        }

        _incomingLog.Enqueue(entry);
        if (Interlocked.Exchange(ref _logFlushScheduled, 1) == 0)
        {
            Dispatch(() => _logTimer.Start());
        }
    }

    private void FlushLog()
    {
        // Antes de vaciar: una línea que llegue mientras tanto programa el siguiente volcado.
        Interlocked.Exchange(ref _logFlushScheduled, 0);
        if (_closing)
        {
            return;
        }

        var logChanged = false;
        var activityChanged = false;
        var sessionReady = false;
        ActivityEvent? lastActivity = null;
        while (_incomingLog.TryDequeue(out var entry))
        {
            logChanged = true;
            _logLines.Enqueue(entry.Formatted);
            if (entry.Activity is { } activity)
            {
                activityChanged = true;
                _activityLines.Enqueue((entry.Timestamp, activity));
                lastActivity = activity;
                sessionReady |= activity.MarksSessionReady;
            }
        }

        if (!logChanged)
        {
            return;
        }

        while (_logLines.Count > MaxLogLines)
        {
            _logLines.Dequeue();
        }

        DetailLogText = string.Join(Environment.NewLine, _logLines);

        if (activityChanged)
        {
            while (_activityLines.Count > MaxActivity)
            {
                _activityLines.Dequeue();
            }

            RenderActivity();
            LastActivityLine = ActivityCopy.ToViewerLine(lastActivity!);
        }

        if (sessionReady)
        {
            _sessionReady = true;
            RefreshStatus();
        }
    }

    private void RenderActivity() =>
        ActivityText = string.Join(Environment.NewLine, _activityLines.Select(l => ActivityCopy.ToPanelLine(l.Timestamp, l.Event)));

    private static void Dispatch(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
        }
        else
        {
            Dispatcher.UIThread.Post(action);
        }
    }

    public async Task ShutdownAsync()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        if (!AutoSaver.FlushAll(out var flushError))
        {
            BridgeLog.Error($"Al cerrar quedaron cambios sin guardar: {flushError}");
        }

        Studio.PersistDeath();
        Overlays.CloseAll(Prefs);
        Runtime.Overlay.GiftReceived -= OnOverlayGift;
        Runtime.Overlay.AlertRaised -= OnOverlayAlert;
        Runtime.Overlay.TwitchRaised -= OnOverlayTwitch;
        Runtime.RulesChanged -= OnRulesChanged;
        Runtime.ProfileChanged -= OnRulesChanged;
        Runtime.Ports.Changed -= OnPortsChanged;
        Runtime.Guard.PausedChanged -= OnViewerPauseChanged;
        BridgeLog.Logged -= OnLogged;

        try
        {
            await Runtime.StopAsync(keepPending: true).ConfigureAwait(true);
        }
        catch
        {
            // ignore
        }

        try
        {
            await Runtime.DisposeAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            BridgeLog.Warn($"Cierre: {ex.Message}");
        }

        // Lo último: hasta aquí todo lo que falle al cerrar queda en el log.
        BridgeLog.Close();
    }

    public async ValueTask DisposeAsync() => await ShutdownAsync().ConfigureAwait(true);
}

