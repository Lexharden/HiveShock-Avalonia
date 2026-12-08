using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Avalonia.Views.Dialogs;
using HiveShock.Hosting;
using HiveShock.Live;
using HiveShock.Logging;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

public sealed partial class StudioViewModel : ViewModelBase, IProfileCardActions
{
    private readonly MainViewModel _shell;
    private bool _loading;

    public StudioViewModel(MainViewModel shell)
    {
        _shell = shell;
        // Arrastrar una tarjeta de juego guarda el nuevo orden (no al rellenar la lista).
        Profiles.CollectionChanged += (_, e) =>
        {
            if (!_loadingProfiles && e.Action == NotifyCollectionChangedAction.Move)
            {
                _shell.Prefs.ProfileOrder = Profiles.Select(p => p.Id).ToList();
                _shell.Prefs.Save();
            }
        };
        _channel = shell.Runtime.Options.TikTokUniqueId;
        _tikTokEnabled = shell.Runtime.Options.TikTokEnabled;
        _twitchEnabled = shell.Runtime.Options.TwitchEnabled;
        _twitchLogin = shell.Runtime.Options.TwitchUserLogin;
        _twitchClientId = shell.Runtime.Options.TwitchClientId;
        _simulate = shell.Runtime.Options.DryRun;
        _selectedMode = BridgeRunMode.Live;
        RefreshProfiles();
        RefreshCapabilities();
        LoadDeathPrefs();
        LoadWebPrefs();
        BoardTransparency.Changed += PersistBoard;
        LoadGiftBoardPrefs();
        CounterDesigner = new CounterDesignerViewModel(shell);
        GoalDesigner = new GoalDesignerViewModel(shell);
        AlertDesigner = new AlertDesignerViewModel(shell);
        TwitchAlertDesigner = new TwitchAlertDesignerViewModel(shell);
        TwitchBoardDesigner = new TwitchBoardDesignerViewModel(shell);
        CounterDesigner.Load();
        GoalDesigner.Load();
        AlertDesigner.Load();
        TwitchAlertDesigner.Load();
        TwitchBoardDesigner.Load();
        _shell.Overlays.TwitchTallyChanged += TwitchBoardDesigner.SyncWithTally;
        _shell.Overlays.TwitchMenuChanged += TwitchBoardDesigner.RefreshPreview;
        _shell.Overlays.GiftsChanged += () =>
        {
            RefreshBoardPreview();
            GoalDesigner.RefreshPreview();
        };
        _shell.Overlays.GoalsChanged += GoalDesigner.SyncWithGoals;
        RefreshStats();
        RefreshPortCards();
        shell.Runtime.Ports.Changed += () =>
            global::Avalonia.Threading.Dispatcher.UIThread.Post(RefreshPortCards);
    }

    private bool _loadingProfiles;

    /// <summary>Tarjetas de juego, en el orden que eligió el usuario arrastrándolas (se guarda en preferencias).</summary>
    public ObservableCollection<ProfileCardViewModel> Profiles { get; } = [];

    /// <summary>El perfil activo es uno propio: se puede borrar.</summary>
    public bool ActiveIsCustom => _shell.Runtime.Profile.IsCustom;

    [ObservableProperty] private string _channel = "";
    [ObservableProperty] private BridgeRunMode _selectedMode = BridgeRunMode.Live;
    [ObservableProperty] private bool _simulate;
    [ObservableProperty] private string _gameStatus = "";
    [ObservableProperty] private string _mappingSummary = "";
    [ObservableProperty] private bool _supportsDeath;
    [ObservableProperty] private bool _canRescue;
    [ObservableProperty] private bool _canDeleteSave;
    [ObservableProperty] private bool _hasGameTools;
    [ObservableProperty] private string _rescueLabel = Loc.T("studio.rescue");
    [ObservableProperty] private string _deleteSaveLabel = Loc.T("studio.delete_save");
    [ObservableProperty] private string _connectLabel = Loc.T("studio.connect");
    [ObservableProperty] private bool _tikTokEnabled = true;
    [ObservableProperty] private bool _twitchEnabled = true;
    [ObservableProperty] private string _twitchLogin = "";
    [ObservableProperty] private string _twitchClientId = "";
    [ObservableProperty] private string _tikTokPortStatus = Loc.T("studio.port_off");
    [ObservableProperty] private string _twitchPortStatus = Loc.T("studio.port_off");
    [ObservableProperty] private bool _tikTokLive;
    [ObservableProperty] private bool _tikTokConnecting;
    [ObservableProperty] private bool _tikTokError;
    [ObservableProperty] private bool _twitchBusy;

    public bool CanEditSetup => !_shell.IsRunning;
    public bool CanConnect => !_shell.IsBusy;
    public bool IsToneConnecting => _shell.StatusTone == "connecting";
    public bool IsToneLive => _shell.StatusTone == "live";
    public bool IsToneOk => _shell.StatusTone == "ok";

    public bool IsModeLive
    {
        get => SelectedMode == BridgeRunMode.Live;
        set { if (value) SelectedMode = BridgeRunMode.Live; }
    }

    public bool IsModeCapture
    {
        get => SelectedMode == BridgeRunMode.Capture;
        set { if (value) SelectedMode = BridgeRunMode.Capture; }
    }

    public bool IsModeSdk
    {
        get => SelectedMode == BridgeRunMode.Sdk;
        set { if (value) SelectedMode = BridgeRunMode.Sdk; }
    }

    public bool TwitchHasAccount => !string.IsNullOrWhiteSpace(TwitchLogin);
    public bool CanTwitchConnect => CanEditSetup && !TwitchBusy;
    public bool CaptureNeedsTikTok => SelectedMode == BridgeRunMode.Capture;

    public string ModeHint => SelectedMode switch
    {
        BridgeRunMode.Capture => Loc.T("studio.mode_hint_capture"),
        BridgeRunMode.Sdk => Loc.T("studio.mode_hint_sdk"),
        _ => Loc.T("studio.mode_hint_live"),
    };

    public string ChannelSummary
    {
        get
        {
            var parts = new List<string>();
            if (TikTokEnabled && !string.IsNullOrWhiteSpace(Channel))
            {
                parts.Add($"TikTok @{Channel.Trim().TrimStart('@')}");
            }
            else if (TikTokEnabled)
            {
                parts.Add(Loc.T("studio.tiktok_no_user"));
            }

            if (TwitchHasAccount)
            {
                parts.Add($"Twitch @{TwitchLogin}");
            }
            else if (TwitchEnabled)
            {
                parts.Add(Loc.T("studio.twitch_no_account"));
            }

            return parts.Count == 0
                ? Loc.T("studio.no_channel_ready")
                : string.Join(" · ", parts);
        }
    }

    public string SessionHint => _shell.StatusTone switch
    {
        "connecting" => Loc.T("studio.session_connecting"),
        "live" => string.IsNullOrWhiteSpace(_shell.Runtime.Ports.StatusSummary())
            ? Loc.T("studio.session_live")
            : _shell.Runtime.Ports.StatusSummary() + ".",
        "ok" => $"{_shell.StatusText}.",
        _ => GameStatus,
    };

    public void RefreshProfiles()
    {
        _loadingProfiles = true;
        try
        {
            var order = _shell.Prefs.ProfileOrder;
            var hidden = _shell.Runtime.ListHiddenProfiles();
            HiddenCount = hidden.Count;
            var cards = _shell.Runtime.ListProfiles().Select(p => (Profile: p, Hidden: false));
            if (ShowHidden)
            {
                cards = cards.Concat(hidden.Select(p => (Profile: p, Hidden: true)));
            }

            Profiles.Clear();
            foreach (var card in cards
                         .Select((x, i) => (Card: new ProfileCardViewModel(x.Profile, x.Profile.Id == _shell.Runtime.Profile.Id, x.Hidden, this), Index: i))
                         .OrderBy(x => order.IndexOf(x.Card.Id) is var at and >= 0 ? at : order.Count + x.Index)
                         .Select(x => x.Card))
            {
                Profiles.Add(card);
            }
        }
        finally
        {
            _loadingProfiles = false;
        }

        OnPropertyChanged(nameof(ActiveIsCustom));
        GameStatus = Loc.T("studio.game_ready", _shell.Runtime.Profile.ShortDisplayName);
        RefreshCapabilities();
        LoadGameHost();
    }

    public void RefreshCapabilities()
    {
        var info = _shell.Runtime.Profile.Info;
        SupportsDeath = info.SupportsDeathEvents;
        CanRescue = info.SupportsRescue;
        CanDeleteSave = info.SupportsDeleteSave;
        HasGameTools = SupportsDeath || CanRescue || CanDeleteSave;
        RescueLabel = info.Label("rescue", Loc.T("studio.rescue"));
        var delete = info.Label("delete_save", Loc.T("studio.delete_save"));
        var cut = delete.IndexOf('(');
        DeleteSaveLabel = cut > 0 ? delete[..cut].Trim() : delete;
    }

    /// <summary>Cambió el idioma: estados, etiquetas y títulos predeterminados de los overlays salen en el nuevo.</summary>
    public override void OnLanguageChanged()
    {
        if (OverlayTitles.IsCounterDefault(CounterTitleText))
        {
            CounterTitleText = OverlayTitles.ResolveCounter(CounterTitleText, LivesMode);
        }

        if (OverlayTitles.IsGifts(GiftsTitleText))
        {
            GiftsTitleText = OverlayTitles.Gifts;
        }

        GameStatus = Loc.T("studio.game_ready", _shell.Runtime.Profile.ShortDisplayName);
        RefreshCapabilities();
        RefreshStats();
        RefreshConnectLabel();
        RefreshPortCards();
        RefreshWebStatus();
        RefreshCounter();
        RefreshOverlayPreviews();
        base.OnLanguageChanged();
    }

    public void RefreshStats()
    {
        MappingSummary = Loc.Instance.Plural("studio.mapping_summary", _shell.Runtime.Gifts.Snapshot.Groups.Count);
    }

    public void RefreshConnectLabel()
    {
        if (_shell.StatusTone == "connecting")
        {
            ConnectLabel = _shell.IsRunning ? Loc.T("common.cancel") : Loc.T("shell.status_connecting");
        }
        else if (_shell.IsRunning)
        {
            ConnectLabel = SelectedMode switch
            {
                BridgeRunMode.Capture => Loc.T("studio.disconnect_capture"),
                BridgeRunMode.Sdk => Loc.T("studio.disconnect_sdk"),
                _ => Loc.T("studio.disconnect"),
            };
        }
        else
        {
            ConnectLabel = SelectedMode switch
            {
                BridgeRunMode.Capture => Loc.T("studio.connect_capture"),
                BridgeRunMode.Sdk => Loc.T("studio.connect_sdk"),
                _ => Loc.T("studio.connect"),
            };
        }

        OnPropertyChanged(nameof(IsToneConnecting));
        OnPropertyChanged(nameof(IsToneLive));
        OnPropertyChanged(nameof(IsToneOk));
        OnPropertyChanged(nameof(SessionHint));
    }

    public void OnRunningChanged()
    {
        OnPropertyChanged(nameof(CanEditSetup));
        OnPropertyChanged(nameof(CanConnect));
        RefreshConnectLabel();
        RefreshPortCards();
    }

    public void RefreshPortCards()
    {
        var tiktok = _shell.Runtime.Ports.Get(LivePortIds.TikTok);
        var twitch = _shell.Runtime.Ports.Get(LivePortIds.Twitch);
        TikTokPortStatus = PortStatusLabel(tiktok.Status, tiktok.Message, TikTokEnabled);
        TwitchPortStatus = PortStatusLabel(twitch.Status, twitch.Message, TwitchEnabled);
        TikTokLive = TikTokEnabled && tiktok.Status == LivePortStatus.Live;
        TikTokConnecting = TikTokEnabled && tiktok.Status == LivePortStatus.Connecting;
        TikTokError = TikTokEnabled && tiktok.Status == LivePortStatus.Error;
        TwitchLogin = _shell.Runtime.Options.TwitchUserLogin;
        TwitchClientId = _shell.Runtime.Options.TwitchClientId;
        OnPropertyChanged(nameof(TwitchHasAccount));
        OnPropertyChanged(nameof(CanTwitchConnect));
        OnPropertyChanged(nameof(SessionHint));
        OnPropertyChanged(nameof(ChannelSummary));
    }

    private static string PortStatusLabel(LivePortStatus status, string message, bool enabled)
    {
        if (!enabled)
        {
            return Loc.T("studio.port_unused");
        }

        return status switch
        {
            LivePortStatus.Connecting => string.IsNullOrWhiteSpace(message) ? Loc.T("shell.status_connecting") : message,
            LivePortStatus.Live => Loc.T("shell.status_live"),
            LivePortStatus.Error => string.IsNullOrWhiteSpace(message) ? Loc.T("common.error") : message,
            LivePortStatus.Ended => Loc.T("studio.port_ended"),
            _ => Loc.T("shell.status_ready"),
        };
    }

    partial void OnChannelChanged(string value) => OnPropertyChanged(nameof(ChannelSummary));
    partial void OnTikTokEnabledChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        _shell.Runtime.SetTikTokEnabled(value);
        RefreshPortCards();
    }

    partial void OnTwitchEnabledChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        _shell.Runtime.SetTwitchEnabled(value);
        RefreshPortCards();
    }

    partial void OnSelectedModeChanged(BridgeRunMode value)
    {
        RefreshConnectLabel();
        OnPropertyChanged(nameof(IsModeLive));
        OnPropertyChanged(nameof(IsModeCapture));
        OnPropertyChanged(nameof(IsModeSdk));
        OnPropertyChanged(nameof(CaptureNeedsTikTok));
        OnPropertyChanged(nameof(ModeHint));
        OnPropertyChanged(nameof(ChannelSummary));
    }

    [RelayCommand]
    private async Task NewProfileAsync()
    {
        if (_shell.IsRunning)
        {
            _shell.Dialogs.Info(Loc.T("studio.new_profile"), Loc.T("studio.new_profile_running"));
            return;
        }

        var request = await _shell.Dialogs.NewProfileAsync(_shell.Runtime.Profile.ShortDisplayName);
        if (request is not { } req)
        {
            return;
        }

        // Lo pendiente se guarda en el perfil de origen antes de crear (la copia parte de lo guardado) y de cambiar.
        if (!_shell.FlushPendingEdits(Loc.T("studio.new_profile")))
        {
            return;
        }

        try
        {
            var created = _shell.Runtime.CreateProfile(req.Name, req.Template);
            _shell.Runtime.SwitchProfile(created.Id);
            _shell.OnProfileChanged();
            BridgeLog.Info($"Perfil propio creado: {created.DisplayName}");
        }
        catch (Exception ex)
        {
            _shell.Dialogs.Error(Loc.T("studio.new_profile"), ex.Message);
            RefreshProfiles();
        }
    }

    /// <summary>Botón «Borrar este perfil»: el activo, si es propio.</summary>
    [RelayCommand]
    private Task DeleteProfileAsync()
    {
        var profile = _shell.Runtime.Profile;
        return profile.IsCustom ? DeleteAsync(profile.Id, profile.DisplayName) : Task.CompletedTask;
    }

    Task IProfileCardActions.DeleteCardAsync(ProfileCardViewModel card) =>
        card.CanDelete ? DeleteAsync(card.Id, card.DisplayName) : Task.CompletedTask;

    private async Task DeleteAsync(string profileId, string displayName)
    {
        if (_shell.IsRunning)
        {
            _shell.Dialogs.Info(Loc.T("studio.delete_profile"), Loc.T("studio.delete_profile_running"));
            return;
        }

        if (!await _shell.Dialogs.ConfirmAsync(
                Loc.T("studio.delete_profile"),
                Loc.T("studio.delete_profile_confirm", displayName)))
        {
            return;
        }

        var wasActive = IsActive(profileId);
        // Borrar el activo cambia a otro: lo pendiente se guarda antes en el que se va (como al cambiar de juego).
        if (wasActive && !_shell.FlushPendingEdits(Loc.T("studio.delete_profile")))
        {
            return;
        }

        try
        {
            _shell.Runtime.DeleteProfile(profileId);
        }
        catch (Exception ex)
        {
            _shell.Dialogs.Error(Loc.T("studio.delete_profile"), ex.Message);
        }

        AfterListChanged(wasActive);
    }

    /// <summary>Quita de la lista un perfil del catálogo. Reversible, así que sin confirmación.</summary>
    void IProfileCardActions.HideCard(ProfileCardViewModel card)
    {
        if (!card.CanHide)
        {
            return;
        }

        if (_shell.IsRunning)
        {
            _shell.Dialogs.Info(Loc.T("studio.hide_profile"), Loc.T("studio.hide_profile_running"));
            return;
        }

        var wasActive = IsActive(card.Id);
        if (wasActive && !_shell.FlushPendingEdits(Loc.T("studio.hide_profile")))
        {
            return;
        }

        try
        {
            _shell.Runtime.HideProfile(card.Id);
        }
        catch (Exception ex)
        {
            _shell.Dialogs.Error(Loc.T("studio.hide_profile"), ex.Message);
        }

        AfterListChanged(wasActive);
    }

    void IProfileCardActions.ShowCard(ProfileCardViewModel card)
    {
        if (!card.CanShow)
        {
            return;
        }

        _shell.Runtime.ShowProfile(card.Id);
        if (HiddenCount <= 1)
        {
            ShowHidden = false; // era el último oculto: la vista normal ya lo incluye
        }

        RefreshProfiles();
    }

    /// <summary>Muestra también los perfiles del catálogo ocultos (atenuados), para poder recuperarlos.</summary>
    [ObservableProperty] private bool _showHidden;

    /// <summary>Cuántos perfiles del catálogo están ocultos.</summary>
    [ObservableProperty] private int _hiddenCount;

    public bool HasHiddenProfiles => HiddenCount > 0;

    public string ShowHiddenLabel => ShowHidden ? Loc.T("studio.hidden_collapse") : Loc.T("studio.hidden_show", HiddenCount);

    partial void OnShowHiddenChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowHiddenLabel));
        RefreshProfiles();
    }

    partial void OnHiddenCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasHiddenProfiles));
        OnPropertyChanged(nameof(ShowHiddenLabel));
    }

    [RelayCommand]
    private void ToggleShowHidden() => ShowHidden = !ShowHidden;

    private bool IsActive(string profileId) =>
        string.Equals(profileId, _shell.Runtime.Profile.Id, StringComparison.OrdinalIgnoreCase);

    /// <summary>Si el activo se fue de la lista el runtime ya cambió a otro: se avisa a toda la app; si no, basta la lista.</summary>
    private void AfterListChanged(bool activeChanged)
    {
        if (activeChanged && !IsActive(_shell.Runtime.Profile.Id))
        {
            _shell.OnProfileChanged();
        }

        RefreshProfiles();
    }

    [RelayCommand]
    private void SelectProfile(ProfileCardViewModel? card)
    {
        if (card == null)
        {
            return;
        }

        if (string.Equals(card.Id, _shell.Runtime.Profile.Id, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (_shell.IsRunning)
        {
            _shell.Dialogs.Info(Loc.T("studio.switch_game"), Loc.T("studio.switch_game_running"));
            return;
        }

        // Lo pendiente se guarda en el perfil de origen ANTES de cambiar; si no, se escribiría en el nuevo.
        if (!_shell.FlushPendingEdits(Loc.T("studio.game")))
        {
            RefreshProfiles();
            return;
        }

        try
        {
            _shell.Runtime.SwitchProfile(card.Id);
            _shell.OnProfileChanged();
            BridgeLog.Info($"Perfil activo: {_shell.Runtime.Profile.DisplayName}", Activity.Of(Activity.ProfileChanged, _shell.Runtime.Profile.DisplayName));
        }
        catch (Exception ex)
        {
            _shell.Dialogs.Error(Loc.T("studio.game"), ex.Message);
            RefreshProfiles();
        }
    }

    [RelayCommand]
    private void SaveChannel()
    {
        try
        {
            _shell.Runtime.SaveChannel(Channel);
            Channel = _shell.Runtime.Options.TikTokUniqueId;
            BridgeLog.Info($"Canal guardado: @{_shell.Runtime.Options.TikTokUniqueId}", Activity.Of(Activity.TikTokUserSaved, _shell.Runtime.Options.TikTokUniqueId));
        }
        catch (Exception ex)
        {
            _shell.Dialogs.Warn(Loc.T("studio.tiktok_user"), ex.Message);
        }
    }

    [RelayCommand]
    private Task ConnectAsync() => _shell.ToggleConnectionAsync();

    [RelayCommand]
    private void ResetCounter()
    {
        _shell.Runtime.ResetDeathCounter();
        PersistDeath();
        RefreshCounter();
    }

    [RelayCommand]
    private async Task RescueAsync()
    {
        try
        {
            await _shell.Runtime.RescueAsync().ConfigureAwait(true);
            BridgeLog.Info("Rescate enviado al juego.");
        }
        catch (Exception ex)
        {
            _shell.Dialogs.Error(RescueLabel, ex.Message);
        }
    }

    [RelayCommand]
    private async Task DeleteSaveAsync()
    {
        if (!await _shell.Dialogs.ConfirmAsync(
                Loc.T("studio.delete_save"),
                Loc.T("studio.delete_save_confirm")))
        {
            return;
        }

        if (!await _shell.Dialogs.ConfirmTypedAsync(
                Loc.T("studio.delete_save_typed_title"),
                Loc.T("studio.delete_save_typed", Loc.T("studio.delete_save_word")),
                Loc.T("studio.delete_save_word")))
        {
            return;
        }

        try
        {
            await _shell.Runtime.DeleteSaveAsync().ConfigureAwait(true);
            _shell.Runtime.ResetDeathCounter();
            PersistDeath();
            RefreshCounter();
            BridgeLog.Info("Orden de borrar la partida enviada al juego.");
        }
        catch (Exception ex)
        {
            _shell.Dialogs.Error(Loc.T("studio.delete_save"), ex.Message);
        }
    }

    [RelayCommand]
    private async Task ConnectTwitchAsync()
    {
        TwitchBusy = true;
        var cts = new CancellationTokenSource();
        var dlg = new TwitchDeviceDialog();
        var progress = new Progress<TwitchDeviceStart>(dlg.ShowStart);
        dlg.Closed += (_, _) => cts.Cancel();
        var owner = _shell.Dialogs.Owner;
        try
        {
            var login = _shell.Runtime.LoginTwitchAsync(progress, cts.Token);
            var shown = owner != null
                ? dlg.ShowDialog<bool?>(owner)
                : ShowLoose(dlg);
            try
            {
                await login.ConfigureAwait(true);
                dlg.Close(true);
            }
            catch (OperationCanceledException)
            {
                // cancel
            }

            await shown.ConfigureAwait(true);
            RefreshPortCards();
            // Con la cuenta (o el permiso) nuevo ya se pueden leer las recompensas de puntos del canal.
            if (TwitchHasAccount)
            {
                await _shell.Events.LoadChannelRewardsAsync().ConfigureAwait(true);
            }
        }
        catch (Exception ex)
        {
            dlg.Close(false);
            _shell.Dialogs.Error("Twitch", ex.Message);
        }
        finally
        {
            TwitchBusy = false;
            OnPropertyChanged(nameof(CanTwitchConnect));
        }
    }

    partial void OnTwitchBusyChanged(bool value) => OnPropertyChanged(nameof(CanTwitchConnect));

    private static Task ShowLoose(global::Avalonia.Controls.Window dlg)
    {
        var tcs = new TaskCompletionSource<bool?>();
        dlg.Closed += (_, _) => tcs.TrySetResult(false);
        dlg.Show();
        return tcs.Task;
    }

    [RelayCommand]
    private void DisconnectTwitch()
    {
        _shell.Runtime.LogoutTwitch();
        _shell.Events.ForgetChannelRewards();
        RefreshPortCards();
    }

    [RelayCommand]
    private void SaveTwitchClientId()
    {
        if (string.IsNullOrWhiteSpace(TwitchClientId))
        {
            _shell.Dialogs.Warn("Twitch", Loc.T("studio.twitch_client_id_empty"));
            return;
        }

        _shell.Runtime.SaveTwitchClientId(TwitchClientId);
        BridgeLog.Info("Twitch Client ID guardado.", Activity.Of(Activity.TwitchClientIdSaved));
    }

    public bool EnsureChannelSaved()
    {
        if (!string.IsNullOrWhiteSpace(Channel) &&
            !string.Equals(Channel.Trim(), _shell.Runtime.Options.TikTokUniqueId, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                _shell.Runtime.SaveChannel(Channel);
                Channel = _shell.Runtime.Options.TikTokUniqueId;
            }
            catch (Exception ex)
            {
                _shell.Dialogs.Warn("TikTok", ex.Message);
                return false;
            }
        }

        _shell.Runtime.SetTikTokEnabled(TikTokEnabled);
        _shell.Runtime.SetTwitchEnabled(TwitchEnabled);

        if (SelectedMode is BridgeRunMode.Capture)
        {
            if (!_shell.Runtime.Options.TikTokReady)
            {
                _shell.Dialogs.Warn("TikTok", Loc.T("studio.capture_needs_tiktok"));
                return false;
            }
        }
        else if (SelectedMode is BridgeRunMode.Live)
        {
            if (!_shell.Runtime.Options.HasAnyLivePort)
            {
                _shell.Dialogs.Warn(Loc.T("studio.channels"), Loc.T("studio.no_live_channel"));
                return false;
            }
        }

        _shell.Runtime.SetDryRun(Simulate);
        return true;
    }
}
