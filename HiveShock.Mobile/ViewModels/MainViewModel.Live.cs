using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Hosting;
using HiveShock.Live;
using HiveShock.Logging;
using HiveShock.Mobile.Services;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels;

/// <summary>Una línea del registro técnico (Ajustes → Registro).</summary>
public sealed record LogLine(string Time, string Text, bool IsWarn);

/// <summary>Directo: conectar y detener, estado, pausa, modo ensayo, contador, resumen y actividad.</summary>
public sealed partial class MainViewModel
{
    private const int MaxLogLines = 300;

    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _logTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly ConcurrentQueue<LogLine> _pendingLog = new();
    private DateTime? _liveSince;
    private bool _configuringCounter;

    public ActivityFeed Feed { get; } = new();
    public SessionStats Stats { get; } = new();

    /// <summary>Registro técnico completo (lo informativo no va al feed para no taparlo).</summary>
    public ObservableCollection<LogLine> LogLines { get; } = [];

    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private bool _isLive;
    [ObservableProperty] private bool _isConnecting;
    [ObservableProperty] private string _statusTitle = Loc.T("mobile.ui.listo_para_conectar");
    [ObservableProperty] private string _statusDetail = "";
    [ObservableProperty] private string _elapsedText = "";
    [ObservableProperty] private bool _isPaused;
    [ObservableProperty] private bool _isDryRun;
    [ObservableProperty] private EffectItem? _selectedEffect;
    [ObservableProperty] private string _keepAliveLostText = "";
    [ObservableProperty] private bool _confirmingDeleteSave;
    [ObservableProperty] private BackgroundStatus _background = BackgroundStatus.AllGood;

    // Contador
    [ObservableProperty] private int _counterValue;
    [ObservableProperty] private bool _counterLives;
    [ObservableProperty] private string _counterStartText = "0";

    public bool CanEdit => !IsRunning;
    public bool HasKeepAliveLost => KeepAliveLostText.Length > 0;
    public string ConnectLabel => IsRunning ? Loc.T("mobile.ui.detener_directo") : IsConnecting ? Loc.T("shell.status_connecting") : Loc.T("mobile.ui.connect");
    public bool CanConnect => !IsConnecting;

    public bool SupportsCounter => Runtime.Profile.Info.SupportsDeathEvents;
    public bool SupportsRescue => Runtime.Profile.Info.SupportsRescue;
    public bool SupportsDeleteSave => Runtime.Profile.Info.SupportsDeleteSave;
    public bool HasGameActions => SupportsRescue || SupportsDeleteSave;
    public string CounterTitle => CounterLives ? Loc.T("overlay_title.lives") : Loc.T("overlay_title.deaths");

    /// <summary>Falta algo para poder conectar (usuario de TikTok o cuenta de Twitch).</summary>
    public bool NeedsSetup => !Runtime.Options.HasAnyLivePort && !(TikTokEnabled && TikTokUser.Trim().TrimStart('@').Length > 0);

    public bool NeedsBackgroundPermissions => !Background.IsComplete;

    // Píldoras de estado
    public string TikTokChip => !TikTokEnabled ? Loc.T("mobile.ui.tiktok_apagado")
        : string.IsNullOrWhiteSpace(TikTokUser) ? Loc.T("studio.tiktok_no_user")
        : "@" + TikTokUser.Trim().TrimStart('@');
    public string TwitchChip => !TwitchEnabled ? Loc.T("mobile.ui.twitch_apagado")
        : string.IsNullOrWhiteSpace(Runtime.Options.TwitchUserLogin) ? Loc.T("studio.twitch_no_account")
        : "@" + Runtime.Options.TwitchUserLogin;
    public string GameChip => $"{GameName} · {(HostIsLocal ? Loc.T("mobile.ui.this_phone") : GameHost.Trim())}";
    public bool TikTokOn => PortIs(LivePortIds.TikTok, LivePortStatus.Live);
    public bool TwitchOn => PortIs(LivePortIds.Twitch, LivePortStatus.Live);
    public bool TikTokProblem => PortIs(LivePortIds.TikTok, LivePortStatus.Error);
    public bool TwitchProblem => PortIs(LivePortIds.Twitch, LivePortStatus.Error);

    private bool PortIs(string id, LivePortStatus status) => IsRunning && Runtime.Ports.Get(id).Status == status;

    private void InitLive()
    {
        _clock.Tick += (_, _) => UpdateElapsed();
        _logTimer.Tick += (_, _) => FlushLog();
        _logTimer.Start();
        IsPaused = Runtime.Guard.IsPaused;
        Runtime.Ports.Changed += OnPortsChanged;
        Runtime.Goals.Changed += OnGoalsChanged;
        Runtime.Guard.PausedChanged += OnPausedChanged;
        Runtime.DeathCounter.Changed += OnCounterChanged;
        Runtime.Overlay.AlertRaised += OnAlert;
        Runtime.Overlay.GiftReceived += OnEffectFired;
        MobileHost.KeepAliveLost += OnKeepAliveLost;
        MobileHost.NotificationAction += OnNotificationAction;
        RefreshStatus();
    }

    private void DisposeLive()
    {
        _clock.Stop();
        _logTimer.Stop();
        Runtime.Ports.Changed -= OnPortsChanged;
        Runtime.Goals.Changed -= OnGoalsChanged;
        Runtime.Guard.PausedChanged -= OnPausedChanged;
        Runtime.DeathCounter.Changed -= OnCounterChanged;
        Runtime.Overlay.AlertRaised -= OnAlert;
        Runtime.Overlay.GiftReceived -= OnEffectFired;
        MobileHost.KeepAliveLost -= OnKeepAliveLost;
        MobileHost.NotificationAction -= OnNotificationAction;
    }

    // ------------------------------------------------------------------ conectar / detener

    [RelayCommand]
    private async Task ConnectAsync()
    {
        if (Runtime.IsRunning)
        {
            await StopAsync().ConfigureAwait(true);
            return;
        }

        SaveNow();
        IsConnecting = true;
        KeepAliveLostText = "";
        RefreshStatus();
        try
        {
            Runtime.SaveGameHost(GameHost);
            if (TikTokEnabled)
            {
                var user = TikTokUser.Trim().TrimStart('@');
                if (!string.IsNullOrWhiteSpace(user))
                {
                    Runtime.SaveChannel(user);
                    TikTokUser = Runtime.Options.TikTokUniqueId;
                }
            }

            Runtime.SetTikTokEnabled(TikTokEnabled);
            Runtime.SetTwitchEnabled(TwitchEnabled);
            if (!Runtime.Options.HasAnyLivePort)
            {
                Toast(Loc.T("mobile.ui.escribe_tu_usuario_de_tiktok"), error: true);
                return;
            }

            // La notificación es lo que mantiene vivo el directo con la pantalla apagada: se pide aquí, cuando
            // tiene sentido, no nada más abrir la app.
            if (!MobileHost.GetBackgroundStatus().Notifications)
            {
                MobileHost.RequestNotifications();
            }

            Runtime.SetDryRun(IsDryRun);
            Stats.Reset();
            await Runtime.StartAsync(BridgeRunMode.Live).ConfigureAwait(true);
            _liveSince = DateTime.Now;
            _clock.Start();
            StartKeepAlive();
            _ = WatchAsync();
            Feed.Add(IsDryRun ? Loc.T("mobile.ui.conectado_en_modo_ensayo_no") : Loc.T("mobile.ui.conectado_puedes_abrir_el_juego"));
        }
        catch (Exception ex)
        {
            Toast(ex.Message, error: true);
        }
        finally
        {
            IsConnecting = false;
            RefreshStatus();
        }
    }

    private async Task StopAsync()
    {
        StopKeepAlive();
        try
        {
            await Runtime.StopAsync().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            // desconexión
        }

        RefreshStatus();
    }

    private async Task WatchAsync()
    {
        try
        {
            await Runtime.WaitUntilStoppedAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            BridgeLog.Warn($"Puente detenido con error: {ex.Message}");
        }

        StopKeepAlive();
        Dispatcher.UIThread.Post(RefreshStatus);
    }

    private void StartKeepAlive()
    {
        try
        {
            MobileHost.StartKeepAlive();
            MobileHost.UpdateLiveNotification(NotificationState());
        }
        catch (Exception ex)
        {
            Toast(Loc.T("mobile.ui.background_failed", ex.Message), error: true);
        }
    }

    private static void StopKeepAlive()
    {
        try
        {
            MobileHost.StopKeepAlive();
        }
        catch (Exception ex)
        {
            BridgeLog.Warn($"Servicio en segundo plano: {ex.Message}");
        }
    }

    private LiveNotificationState NotificationState() => new(
        IsPaused,
        IsPaused ? Loc.T("mobile.ui.efectos_en_pausa_toca_para") : IsDryRun ? Loc.T("mobile.ui.modo_ensayo_toca_para_volver") : Loc.T("mobile.ui.directo_activo_toca_para_volver"));

    /// <summary>Android cortó el segundo plano (tope de ~6 h): se da el directo por terminado y se avisa.</summary>
    private void OnKeepAliveLost() => Dispatcher.UIThread.Post(async () =>
    {
        KeepAliveLostText = Loc.T("mobile.ui.android_corto_el_segundo_plano");
        if (Runtime.IsRunning)
        {
            await StopAsync().ConfigureAwait(true);
        }
    });

    private void OnNotificationAction(string action) => Dispatcher.UIThread.Post(async () =>
    {
        switch (action)
        {
            case "pause":
                IsPaused = true;
                break;
            case "resume":
                IsPaused = false;
                break;
            case "stop" when Runtime.IsRunning:
                await StopAsync().ConfigureAwait(true);
                break;
        }
    });

    [RelayCommand]
    private void DismissKeepAliveLost() => KeepAliveLostText = "";

    // ------------------------------------------------------------------ estado

    private void RefreshStatus()
    {
        var running = Runtime.IsRunning;
        IsRunning = running;
        IsLive = Runtime.Ports.AnyLive();
        if (!running)
        {
            _clock.Stop();
            _liveSince = null;
            ElapsedText = "";
        }

        StatusTitle = IsConnecting ? Loc.T("shell.status_connecting")
            : !running ? Loc.T("mobile.ui.listo_para_conectar")
            : IsPaused ? Loc.T("mobile.ui.en_pausa")
            : IsLive ? Loc.T("common.en_vivo")
            : Loc.T("mobile.ui.esperando_al_directo");
        StatusDetail = !running
            ? (NeedsSetup ? Loc.T("mobile.ui.configura_tiktok_o_twitch_en") : Loc.T("mobile.ui.pulsa_conectar_cuando_empieces_el"))
            : Runtime.Ports.StatusSummary();
        Profile.RefreshCanEdit();
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(ConnectLabel));
        OnPropertyChanged(nameof(CanConnect));
        OnPropertyChanged(nameof(NeedsSetup));
        OnPropertyChanged(nameof(TikTokChip));
        OnPropertyChanged(nameof(TwitchChip));
        OnPropertyChanged(nameof(GameChip));
        OnPropertyChanged(nameof(TikTokOn));
        OnPropertyChanged(nameof(TwitchOn));
        OnPropertyChanged(nameof(TikTokProblem));
        OnPropertyChanged(nameof(TwitchProblem));
        UpdateElapsed();
    }

    private void UpdateElapsed()
    {
        if (_liveSince is not { } since)
        {
            return;
        }

        var t = DateTime.Now - since;
        ElapsedText = t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }

    partial void OnIsConnectingChanged(bool value)
    {
        OnPropertyChanged(nameof(ConnectLabel));
        OnPropertyChanged(nameof(CanConnect));
    }

    partial void OnKeepAliveLostTextChanged(string value) => OnPropertyChanged(nameof(HasKeepAliveLost));

    partial void OnBackgroundChanged(BackgroundStatus value) => OnPropertyChanged(nameof(NeedsBackgroundPermissions));

    private void RefreshBackground() => Background = MobileHost.GetBackgroundStatus();

    [RelayCommand]
    private void RequestNotifications() => MobileHost.RequestNotifications();

    [RelayCommand]
    private void RequestBatteryExemption() => MobileHost.RequestBatteryExemption();

    private void OnPortsChanged() => Dispatcher.UIThread.Post(RefreshStatus);

    private void OnGoalsChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(Events.RefreshGoalProgress);

    // ------------------------------------------------------------------ pausa y ensayo

    partial void OnIsPausedChanged(bool value)
    {
        if (Runtime.Guard.IsPaused != value)
        {
            Runtime.Guard.SetPaused(value);
        }

        if (Runtime.IsRunning)
        {
            MobileHost.UpdateLiveNotification(NotificationState());
        }

        RefreshStatus();
    }

    private void OnPausedChanged(bool paused) => Dispatcher.UIThread.Post(() => IsPaused = paused);

    partial void OnIsDryRunChanged(bool value)
    {
        if (!Runtime.IsRunning)
        {
            Runtime.SetDryRun(value);
        }
    }

    // ------------------------------------------------------------------ probar un efecto

    [RelayCommand]
    private async Task SendEffectAsync()
    {
        if (SelectedEffect is null)
        {
            Toast(Loc.T("mobile.ui.elige_un_efecto"), error: true);
            return;
        }

        try
        {
            Runtime.SaveGameHost(GameHost);
            await Runtime.SendEffectAsync(SelectedEffect.Id).ConfigureAwait(true);
            Feed.Add(Loc.T("mobile.ui.test_effect", SelectedEffect.Display), ActivityKind.Effect);
        }
        catch (Exception ex)
        {
            Toast(ex.Message, error: true);
        }
    }

    // ------------------------------------------------------------------ contador y acciones del juego

    private void ConfigureCounter()
    {
        var counter = Runtime.DeathCounter;
        counter.Configure(Prefs.ResolveCounterMode(), Prefs.CounterStart, resetValue: false);
        counter.Restore(Prefs.CounterValue ?? counter.StartingValue);
        _configuringCounter = true;
        try
        {
            CounterLives = counter.Mode == DeathCounterMode.Lives;
            CounterStartText = counter.StartingValue.ToString();
        }
        finally
        {
            _configuringCounter = false;
        }

        CounterValue = counter.Value;
        OnPropertyChanged(nameof(CounterTitle));
    }

    private void NotifyGameCapabilities()
    {
        OnPropertyChanged(nameof(SupportsCounter));
        OnPropertyChanged(nameof(SupportsRescue));
        OnPropertyChanged(nameof(SupportsDeleteSave));
        OnPropertyChanged(nameof(HasGameActions));
    }

    private void OnCounterChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        CounterValue = Runtime.DeathCounter.Value;
        Prefs.CounterValue = CounterValue;
        Prefs.Save();
    });

    partial void OnCounterLivesChanged(bool value)
    {
        OnPropertyChanged(nameof(CounterTitle));
        if (_configuringCounter)
        {
            return;
        }

        // Con vidas un inicio de 0 no tiene sentido: se propone 100 (se puede cambiar).
        _configuringCounter = true;
        try
        {
            if (value && (string.IsNullOrWhiteSpace(CounterStartText) || CounterStartText.Trim() == "0"))
            {
                CounterStartText = "100";
            }
        }
        finally
        {
            _configuringCounter = false;
        }

        ApplyCounterSetup();
    }

    partial void OnCounterStartTextChanged(string value)
    {
        if (!_configuringCounter)
        {
            ApplyCounterSetup();
        }
    }

    /// <summary>Cambiar el modo o el inicio deja el contador en su valor inicial.</summary>
    private void ApplyCounterSetup()
    {
        var mode = CounterLives ? DeathCounterMode.Lives : DeathCounterMode.CountUp;
        var start = int.TryParse(CounterStartText.Trim(), out var n) ? Math.Max(0, n) : 0;
        Prefs.CounterMode = CounterLives ? "lives" : "count_up";
        Prefs.CounterStart = start;
        Runtime.DeathCounter.Configure(mode, start, resetValue: true);
        Prefs.CounterValue = Runtime.DeathCounter.Value;
        Prefs.Save();
        CounterValue = Runtime.DeathCounter.Value;
        _overlays?.RefreshCounter();
    }

    [RelayCommand]
    private void CounterStep(string? step)
    {
        var delta = int.TryParse(step, out var d) ? d : 1;
        Runtime.DeathCounter.Restore(Math.Max(0, Runtime.DeathCounter.Value + delta));
    }

    [RelayCommand]
    private void CounterReset() => Runtime.DeathCounter.Reset();

    [RelayCommand]
    private async Task RescueAsync()
    {
        try
        {
            await Runtime.RescueAsync().ConfigureAwait(true);
            Feed.Add(Loc.T("mobile.ui.rescate_enviado_al_juego"), ActivityKind.Effect);
        }
        catch (Exception ex)
        {
            Toast(ex.Message, error: true);
        }
    }

    /// <summary>Doble toque: borrar la partida no tiene vuelta atrás.</summary>
    [RelayCommand]
    private async Task DeleteSaveAsync()
    {
        if (!ConfirmingDeleteSave)
        {
            ConfirmingDeleteSave = true;
            return;
        }

        ConfirmingDeleteSave = false;
        try
        {
            await Runtime.DeleteSaveAsync().ConfigureAwait(true);
            Feed.Add(Loc.T("mobile.ui.borrado_de_partida_enviado_al"), ActivityKind.Warn);
        }
        catch (Exception ex)
        {
            Toast(ex.Message, error: true);
        }
    }

    [RelayCommand]
    private void CancelDeleteSave() => ConfirmingDeleteSave = false;

    // ------------------------------------------------------------------ feed y resumen

    private void OnAlert(object? sender, OverlayAlertEventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        var who = string.IsNullOrWhiteSpace(e.User) ? Loc.T("sample.someone") : e.User;
        if (e.Kind == "follow")
        {
            Stats.AddFollow();
            Feed.Add(Loc.T("mobile.ui.follows_you", who), ActivityKind.Follow);
            return;
        }

        if (e.Kind != "gift")
        {
            return;
        }

        var mapped = Gifts.Rows.FirstOrDefault(r =>
            (e.GiftId.Length > 0 && string.Equals(r.Id, e.GiftId, StringComparison.OrdinalIgnoreCase)) ||
            string.Equals(r.Name, e.Title, StringComparison.OrdinalIgnoreCase));
        var catalog = Runtime.Catalog.FindByKey(e.GiftId.Length > 0 ? e.GiftId : e.Title);
        Stats.AddGift(who, e.Count, mapped?.Diamonds ?? catalog?.Diamonds);
        var image = GiftImageCache.Load(mapped?.Model.ResolvedImagePath ?? catalog?.ImagePath);
        Feed.Add(e.Count > 1 ? Loc.T("mobile.ui.sent_gift_combo", who, e.Title, e.Count) : Loc.T("mobile.ui.sent_gift", who, e.Title), ActivityKind.Gift, image);
    });

    private void OnEffectFired(object? sender, OverlayGiftHitEventArgs e) => Dispatcher.UIThread.Post(Stats.AddEffect);

    /// <summary>
    /// El registro técnico va a su propia página; al feed solo pasan avisos y errores (lo informativo lo cuentan ya
    /// las tarjetas de regalos, seguidores y efectos). Llega desde cualquier hilo.
    /// </summary>
    private void OnLogged(LogEntry entry)
    {
        if (entry.Level != LogLevel.Info)
        {
            Feed.Add(entry.Message, entry.Level == LogLevel.Error ? ActivityKind.Error : ActivityKind.Warn);
        }

        _pendingLog.Enqueue(new LogLine(entry.Timestamp.ToString("HH:mm:ss"), entry.Message, entry.Level != LogLevel.Info));
    }

    /// <summary>Vuelca el registro en bloque (como el feed): cientos de líneas por segundo no traban la pantalla.</summary>
    private void FlushLog()
    {
        if (_pendingLog.IsEmpty)
        {
            return;
        }

        var batch = new List<LogLine>();
        while (_pendingLog.TryDequeue(out var line))
        {
            batch.Add(line);
        }

        foreach (var line in batch.Skip(Math.Max(0, batch.Count - MaxLogLines)))
        {
            LogLines.Insert(0, line);
        }

        while (LogLines.Count > MaxLogLines)
        {
            LogLines.RemoveAt(LogLines.Count - 1);
        }
    }

    [RelayCommand]
    private void ClearActivity() => Feed.Clear();

    [RelayCommand]
    private void CopyLog()
    {
        MobileHost.CopyText(string.Join(Environment.NewLine, LogLines.Reverse().Select(l => $"{l.Time}  {l.Text}")));
        Toast(Loc.T("mobile.ui.registro_copiado"));
    }
}
