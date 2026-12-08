using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Configuration;
using HiveShock.Hosting;
using HiveShock.Logging;
using HiveShock.Mobile.Services;
using HiveShock.Mobile.ViewModels.Overlays;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels;

public sealed partial class ProfileItem : ObservableObject
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string Description { get; init; } = "";

    [ObservableProperty] private bool _isSelected;
}

public sealed partial class EffectItem : ObservableObject
{
    public required string Id { get; init; }

    /// <summary>Nombre en el idioma de la app; se rehace en su sitio al cambiar de idioma.</summary>
    [ObservableProperty] private string _display = "";
}

/// <summary>
/// Estado de toda la app móvil: el puente, el juego, las reglas (regalos, eventos, Twitch) y su guardado automático.
/// El directo (conectar, pausa, contador, feed) está en <c>MainViewModel.Live.cs</c> y las cuentas en
/// <c>MainViewModel.Accounts.cs</c>.
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable, IEffectSource
{
    /// <summary>Espera tras el último cambio antes de guardar: escribir un nombre no guarda en cada tecla.</summary>
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(800);
    private static readonly TimeSpan ToastTime = TimeSpan.FromSeconds(3.5);

    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _hostTimer;
    private readonly DispatcherTimer _toastTimer;
    private GiftFileEditor? _editor;
    private bool _savePending;
    private OverlaysViewModel? _overlays;

    /// <summary>Lo guardado (o cargado) por última vez: si las reglas en pantalla dan lo mismo, no se escribe.</summary>
    private string _savedJson = "";

    public MainViewModel()
    {
        Runtime = MobileHost.Runtime;
        Prefs = MobilePreferences.Load();
        _saveTimer = new DispatcherTimer { Interval = SaveDelay };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveNow();
        };
        _hostTimer = new DispatcherTimer { Interval = SaveDelay };
        _hostTimer.Tick += (_, _) =>
        {
            _hostTimer.Stop();
            SaveHost();
        };
        _toastTimer = new DispatcherTimer { Interval = ToastTime };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastVisible = false;
        };

        Gifts = new GiftsMapViewModel(this);
        Events = new EventsMapViewModel(this);
        Profile = new ProfileEditorViewModel(this);
        About = new AboutViewModel(Prefs);
        Moderation = new ModerationViewModel(Runtime.Guard);

        _gameHost = Runtime.Options.GameHost;
        _tikTokUser = Runtime.Options.TikTokUniqueId;
        _tikTokEnabled = Runtime.Options.TikTokEnabled;
        _twitchEnabled = Runtime.Options.TwitchEnabled;
        _isDryRun = Runtime.Options.DryRun;
        _rulesSection = string.IsNullOrWhiteSpace(Prefs.RulesSection) ? "gifts" : Prefs.RulesSection;

        RefreshProfiles();
        RefreshEffects();
        ConfigureCounter();
        ReloadMappings();
        Profile.Load();
        RefreshTwitchAccount();
        RefreshBackground();
        InitLive();
        _overlays = new OverlaysViewModel(this);

        BridgeLog.Logged += OnLogged;
        Loc.Instance.LanguageChanged += OnLanguageChanged;
        BridgeLog.Init();
        BridgeLog.Info($"Android · {Runtime.Profile.DisplayName}");
        _ = About.CheckOnStartAsync();
    }

    public BridgeRuntime Runtime { get; }
    public MobilePreferences Prefs { get; }
    public GiftsMapViewModel Gifts { get; }
    public EventsMapViewModel Events { get; }
    public ProfileEditorViewModel Profile { get; }
    public AboutViewModel About { get; }
    public ModerationViewModel Moderation { get; }

    /// <summary>Overlays para OBS servidos desde el teléfono (Ajustes → Overlays para OBS).</summary>
    public OverlaysViewModel Overlays => _overlays!;

    public ObservableCollection<ProfileItem> Profiles { get; } = [];
    public ObservableCollection<EffectItem> Effects { get; } = [];

    [ObservableProperty] private string _gameHost = "";
    [ObservableProperty] private string _saveState = "";
    [ObservableProperty] private string _toastText = "";
    [ObservableProperty] private bool _toastVisible;
    [ObservableProperty] private bool _toastIsError;

    /// <summary>Sección abierta en Reglas: gifts, events, goals, chat o twitch.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGiftsSection), nameof(IsEventsSection), nameof(IsGoalsSection),
        nameof(IsChatSection), nameof(IsTwitchSection))]
    private string _rulesSection = "gifts";

    public bool IsGiftsSection { get => RulesSection == "gifts"; set { if (value) RulesSection = "gifts"; } }
    public bool IsEventsSection { get => RulesSection == "events"; set { if (value) RulesSection = "events"; } }
    public bool IsGoalsSection { get => RulesSection == "goals"; set { if (value) RulesSection = "goals"; } }
    public bool IsChatSection { get => RulesSection == "chat"; set { if (value) RulesSection = "chat"; } }
    public bool IsTwitchSection { get => RulesSection == "twitch"; set { if (value) RulesSection = "twitch"; } }

    partial void OnRulesSectionChanged(string value)
    {
        Prefs.RulesSection = value;
        Prefs.Save();
    }

    public string GameName => Runtime.Profile.ShortDisplayName;

    /// <summary>¿El juego está en este teléfono (127.0.0.1)?</summary>
    public bool HostIsLocal => GameHost.Trim() is "" or "127.0.0.1" or "localhost";

    partial void OnGameHostChanged(string value)
    {
        OnPropertyChanged(nameof(HostIsLocal));
        OnPropertyChanged(nameof(GameChip));
        _hostTimer.Stop();
        _hostTimer.Start();
    }

    // ------------------------------------------------------------------ avisos

    /// <summary>Aviso breve abajo de la pantalla (y en el feed).</summary>
    public void Toast(string text, bool error = false)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        ToastText = text;
        ToastIsError = error;
        ToastVisible = true;
        _toastTimer.Stop();
        _toastTimer.Start();
        Feed.Add(text, error ? ActivityKind.Error : ActivityKind.Info);
    }

    /// <summary>Compatibilidad con los editores: un mensaje para el usuario.</summary>
    public void Log(string line) => Toast(line);

    [RelayCommand]
    private void HideToast() => ToastVisible = false;

    // ------------------------------------------------------------------ juego y efectos

    /// <summary>Vuelve a leer todo lo que depende del perfil activo (tras cambiarlo, crearlo o borrarlo).</summary>
    public void OnProfileChanged()
    {
        RefreshProfiles();
        RefreshEffects();
        ConfigureCounter();
        ReloadMappings();
        Profile.Load();
        OnPropertyChanged(nameof(GameName));
        OnPropertyChanged(nameof(GameChip));
        NotifyGameCapabilities();
        _overlays?.PublishAll();
    }

    EffectCatalog IEffectSource.Catalog => Runtime.Effects;

    public bool EffectExists(string effectId) =>
        Effects.Any(e => string.Equals(e.Id, effectId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Nombre para mostrar de un efecto; vacío = «Sin efecto».</summary>
    public string EffectLabel(string? effectId)
    {
        if (string.IsNullOrWhiteSpace(effectId))
        {
            return Loc.T("choice.sin_efecto");
        }

        return Effects.FirstOrDefault(e => string.Equals(e.Id, effectId, StringComparison.OrdinalIgnoreCase))?.Display
               ?? Loc.T("mobile.ui.effect_not_in_game", effectId);
    }

    public string DefaultEffectId()
    {
        var heal = Effects.FirstOrDefault(e => string.Equals(e.Id, "heal", StringComparison.OrdinalIgnoreCase));
        if (heal != null)
        {
            return heal.Id;
        }

        var impulse = Effects.FirstOrDefault(e => string.Equals(e.Id, "impulse", StringComparison.OrdinalIgnoreCase));
        return impulse?.Id ?? Effects.FirstOrDefault()?.Id ?? "";
    }

    [RelayCommand]
    private void SelectProfile(ProfileItem? item)
    {
        if (item is null || item.IsSelected)
        {
            return;
        }

        if (Runtime.IsRunning)
        {
            Toast(Loc.T("mobile.game.deten_el_directo_para_cambiar"), error: true);
            return;
        }

        try
        {
            SaveNow();
            Runtime.SwitchProfile(item.Id);
            OnProfileChanged();
            Toast(Loc.T("mobile.ui.game_set", Runtime.Profile.DisplayName));
        }
        catch (Exception ex)
        {
            Toast(ex.Message, error: true);
        }
    }

    [RelayCommand]
    private void UseThisPhone() => GameHost = "127.0.0.1";

    private void SaveHost()
    {
        try
        {
            Runtime.SaveGameHost(GameHost);
            OnPropertyChanged(nameof(GameChip));
        }
        catch (Exception ex)
        {
            Toast(ex.Message, error: true);
        }
    }

    private void RefreshProfiles()
    {
        Profiles.Clear();
        foreach (var p in Runtime.ListProfiles())
        {
            Profiles.Add(new ProfileItem
            {
                Id = p.Id,
                Title = p.ShortDisplayName,
                Description = GameText.Translate(p.Info.Description),
                IsSelected = p.Id.Equals(Runtime.Profile.Id, StringComparison.OrdinalIgnoreCase),
            });
        }
    }

    private void RefreshEffects()
    {
        Effects.Clear();
        foreach (var (id, label) in Runtime.Effects.ListEntries())
        {
            Effects.Add(new EffectItem { Id = id, Display = label });
        }

        SelectedEffect = Effects.FirstOrDefault(e => e.Id == "heal") ?? Effects.FirstOrDefault();
        Events.NotifyEffects();
        Gifts.NotifyEffects();
    }

    // ------------------------------------------------------------------ reglas: cargar y guardar solo

    public void ReloadMappings()
    {
        try
        {
            _savePending = false;
            _saveTimer.Stop();
            _editor = new GiftFileEditor(Runtime.GiftsPath);
            _editor.Load();
            Gifts.LoadFrom(_editor);
            Events.LoadFrom(_editor);
            _savedJson = Snapshot(_editor);
            SaveState = "";
            _overlays?.RefreshGifts();
        }
        catch (Exception ex)
        {
            Toast(ex.Message, error: true);
        }
    }

    /// <summary>Un editor cambió algo: se guarda solo poco después (sin botón «Guardar»).</summary>
    public void ScheduleSave()
    {
        _savePending = true;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    /// <summary>Guarda ya lo pendiente (al cambiar de juego, conectar o salir de la app).</summary>
    public void SaveNow()
    {
        _saveTimer.Stop();
        if (!_savePending)
        {
            return;
        }

        _savePending = false;
        try
        {
            _editor ??= new GiftFileEditor(Runtime.GiftsPath);
            var json = Snapshot(_editor);
            if (json == _savedJson)
            {
                // Un desplegable que se redibuja también avisa de «cambios»: si el resultado es el mismo, no se
                // toca el archivo.
                return;
            }

            _editor.Save();
            _savedJson = json;
            Runtime.ReloadGifts();
            Events.RefreshGoalProgress();
            _overlays?.RefreshGifts();
            SaveState = Loc.T("mobile.ui.saved_at", DateTime.Now.ToString("HH:mm"));
        }
        catch (Exception ex)
        {
            SaveState = Loc.T("mobile.ui.no_se_pudo_guardar");
            Toast(Loc.T("mobile.ui.save_failed", ex.Message), error: true);
        }
    }

    /// <summary>Las reglas en pantalla tal como quedarían en el archivo.</summary>
    private string Snapshot(GiftFileEditor editor)
    {
        Gifts.ApplyTo(editor);
        Events.ApplyTo(editor);
        return editor.ToJson();
    }

    /// <summary>La app pasa a segundo plano: nada pendiente se puede perder.</summary>
    public void OnPaused()
    {
        SaveNow();
        _overlays?.Flush();
    }

    /// <summary>La app vuelve a primer plano: los permisos pudieron cambiar en Ajustes del sistema.</summary>
    public void OnResumed()
    {
        RefreshBackground();
        RefreshStatus();
        _overlays?.RefreshAddress();
    }

    public void Dispose()
    {
        SaveNow();
        DisposeLive();
        _overlays?.Dispose();
        BridgeLog.Logged -= OnLogged;
        Loc.Instance.LanguageChanged -= OnLanguageChanged;
        _twitchCts?.Cancel();
        _twitchCts?.Dispose();
    }
}
