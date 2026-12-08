using HiveShock.Configuration;
using HiveShock.Hosting;
using HiveShock.Live;
using HiveShock.Logging;
using HiveShock.Networking;
using Microsoft.Extensions.Hosting;
using TikTokLive;
using TikTokLive.Proto;
using HiveShock.Localization;

namespace HiveShock.Services;

public sealed class ConfigWatchService : BackgroundService
{
    private readonly GiftConfigStore _gifts;
    private readonly GiftGoalBank _goals;
    private readonly string _giftsPath;

    public ConfigWatchService(GiftConfigStore gifts, GiftGoalBank goals, LoadedGameProfile profile)
    {
        _gifts = gifts;
        _goals = goals;
        _giftsPath = profile.GiftsPath;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var watcher = new FileSystemWatcher(Path.GetDirectoryName(_giftsPath)!, Path.GetFileName(_giftsPath))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
        };

        var reloadGate = new object();
        var pending = false;

        void ScheduleReload()
        {
            lock (reloadGate)
            {
                if (pending)
                {
                    return;
                }

                pending = true;
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(200, stoppingToken).ConfigureAwait(false);
                    _gifts.Reload(_giftsPath);
                    _goals.ApplyDefinitions(_gifts.Snapshot.Goals);
                    BridgeLog.Info($"gifts.json recargado ({_gifts.Snapshot.Groups.Count} regalos)");
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    BridgeLog.Error($"gifts.json: {ex.Message}");
                }
                finally
                {
                    lock (reloadGate)
                    {
                        pending = false;
                    }
                }
            }, stoppingToken);
        }

        watcher.Changed += (_, _) => ScheduleReload();
        watcher.Created += (_, _) => ScheduleReload();
        watcher.Renamed += (_, _) => ScheduleReload();
        watcher.EnableRaisingEvents = true;

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // shut down
        }
    }
}

public sealed class EffectPumpService : BackgroundService
{
    private readonly EffectDispatcher _dispatcher;
    private readonly BridgeOptions _options;

    public EffectPumpService(EffectDispatcher dispatcher, BridgeOptions options)
    {
        _dispatcher = dispatcher;
        _options = options;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Lo aceptado en una sesión anterior y que no llegó al juego (cierre, crasheo) vuelve a la cola.
            _dispatcher.ReplayPending(TimeSpan.FromSeconds(Math.Max(120, _options.GameRetryWindow.TotalSeconds)));
            await _dispatcher.RunAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // normal shutdown
        }
    }
}

public sealed class TestServerHostedService : BackgroundService
{
    private readonly BridgeOptions _options;
    private readonly TestServer _server;

    public TestServerHostedService(BridgeOptions options, TestServer server)
    {
        _options = options;
        _server = server;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_options.DisableTestServer || _options.CaptureOnly)
        {
            return;
        }

        try
        {
            await _server.RunAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // normal shutdown
        }
        catch (Exception ex)
        {
            BridgeLog.Error($"Pruebas: {ex.Message}");
        }
    }
}

public sealed class TikTokLiveHostedService : BackgroundService, ILivePort
{
    private readonly BridgeOptions _options;
    private readonly GiftCatalogStore _catalog;
    private readonly LiveEffectRouter _router;
    private readonly LivePortHub _hub;
    private readonly ViewerGuard _guard;
#if DEBUG
    private readonly HiveShock.Live.LiveDiagnosticSink? _diagnostics;
#endif

    public TikTokLiveHostedService(
        BridgeOptions options,
        GiftCatalogStore catalog,
        LiveEffectRouter router,
        LivePortHub hub,
        ViewerGuard guard
#if DEBUG
        , HiveShock.Live.LiveDiagnosticSink? diagnostics = null
#endif
        )
    {
        _options = options;
        _catalog = catalog;
        _router = router;
        _hub = hub;
        _guard = guard;
#if DEBUG
        _diagnostics = diagnostics;
#endif
    }

    private readonly ConnectionGap _gap = new();
    private readonly TikTokLive.Connection.ResumePoint _resume = new();
    private readonly ReplayProbe _probe = new();

    public string Id => LivePortIds.TikTok;
    public string DisplayName => "TikTok";
    public bool IsEnabled => _options.TikTokEnabled;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.TikTokUniqueId);
    public LivePortCapability Capabilities =>
        LivePortCapability.Chat | LivePortCapability.Follow | LivePortCapability.Share |
        LivePortCapability.Likes | LivePortCapability.Gifts | LivePortCapability.Catalog;

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => RunAsync(stoppingToken);

    public async Task RunAsync(CancellationToken stoppingToken)
    {
        if (_options.DevMode)
        {
            BridgeLog.Info("Modo pruebas: canales desactivados (solo puerto local → juego)", Activity.Of(Activity.TestReady));
            return;
        }

        if (!_options.TikTokReady)
        {
            return;
        }

        _hub.Set(LivePortIds.TikTok, "TikTok", LivePortStatus.Connecting, "");
        if (_options.CaptureOnly)
        {
            BridgeLog.Info($"Captura de regalos @{_options.TikTokUniqueId} → {_catalog.Path}", Activity.Of(Activity.CaptureStarted));
        }
        else
        {
            BridgeLog.Info($"TikTok conectando @{_options.TikTokUniqueId}", Activity.Of(Activity.TikTokConnecting));
        }

        var backoff = new ReconnectBackoff();
        while (!stoppingToken.IsCancellationRequested)
        {
            var reachedLive = false;
            try
            {
                await ConnectOnceAsync(stoppingToken, () => reachedLive = true).ConfigureAwait(false);
                _hub.Set(LivePortIds.TikTok, "TikTok", LivePortStatus.Connecting, Loc.T("ports.retrying"));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (OperationCanceledException)
            {
                // Cancelación puntual de una conexión; reintenta el bucle.
            }
            catch (Exception ex)
            {
                if (ex.Message.Contains("ttwid", StringComparison.OrdinalIgnoreCase))
                {
                    BridgeLog.Error($"TikTok ttwid: {ex.Message}");
                }
                else
                {
                    BridgeLog.Warn($"TikTok: {ex.Message}", Activity.Of(Activity.TikTokDropped));
                }

                _hub.Set(LivePortIds.TikTok, "TikTok", LivePortStatus.Error, ex.Message);
            }

            _gap.NoteDown();
            var wait = backoff.NextDelay(reachedLive);
            BridgeLog.Warn($"TikTok desconectado. Reintento en {wait.TotalSeconds:0}s", Activity.Of(Activity.TikTokDropped));
            if (!await DelayAsync(wait, stoppingToken).ConfigureAwait(false))
            {
                break;
            }
        }

        _hub.Set(LivePortIds.TikTok, "TikTok", LivePortStatus.Off, "");
    }

    private static async Task<bool> DelayAsync(TimeSpan wait, CancellationToken ct)
    {
        try
        {
            await Task.Delay(wait, ct).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task ConnectOnceAsync(CancellationToken ct, Action onLive)
    {
        var client = new TikTokLiveClient(_options.TikTokUniqueId)
            .MaxRetries(8)
            .StaleTimeout(TimeSpan.FromSeconds(45))
            .Timeout(TimeSpan.FromSeconds(15));

        if (!string.IsNullOrWhiteSpace(_options.TikTokTtwid))
        {
            client.Ttwid(_options.TikTokTtwid);
            BridgeLog.Info("Usando TIKTOK_TTWID del .env");
        }

        if (!string.IsNullOrWhiteSpace(_options.TikTokCookies))
        {
            client.Cookies(_options.TikTokCookies);
        }

        if (_options.TikTokResume)
        {
            client.ResumeFrom(_resume);
        }

        client.OnConnected += roomId =>
        {
            onLive();
            _probe.NoteConnected();
            var gap = _gap.NoteUp();
            var note = gap is { } g ? ConnectionGap.Describe("TikTok", g) : "";
            _hub.Set(LivePortIds.TikTok, "TikTok", LivePortStatus.Live, note);
            BridgeLog.Info($"TikTok conectado room={roomId}", Activity.Of(Activity.TikTokLive));
            if (note.Length > 0)
            {
                BridgeLog.Warn(note);
            }
        };

        client.OnDisconnected += () =>
        {
            BridgeLog.Warn("TikTok desconectado", Activity.Of(Activity.TikTokDropped));
        };

        client.OnReconnecting += info =>
        {
            _gap.NoteDown();
            BridgeLog.Warn($"TikTok reconectando {info.Attempt}/{info.MaxRetries}", Activity.Of(Activity.TikTokReconnecting));
        };

        client.OnLiveEnded += _ =>
        {
            _resume.Clear();
            _hub.Set(LivePortIds.TikTok, "TikTok", LivePortStatus.Ended, Loc.T("ports.ended"));
            BridgeLog.Info("TikTok live terminado", Activity.Of(Activity.TikTokEnded));
        };

        client.OnGift += gift =>
        {
            if (_probe.IsReplay(gift.Common?.CreateTime ?? 0, isGift: true))
            {
                BridgeLog.Warn(
                    $"TikTok reenvió un regalo de antes de reconectar ({ViewerIdentity.TikTok(gift.User).Label}, " +
                    $"{gift.GiftDetails?.GiftName}); total reenviados: {_probe.ReplayedGifts}.");
            }

            _router.HandleTikTokGift(gift, ct);
        };
        client.OnLike += like =>
            _router.HandleLike(ViewerIdentity.TikTok(like.User), like.LikeCount > 0 ? like.LikeCount : 1, ct);
        client.OnFollow += social => _router.HandleFollow(ViewerIdentity.TikTok(social.User), ct);
        client.OnShare += social => _router.HandleShare(ViewerIdentity.TikTok(social.User), ct);
        client.OnChat += chat =>
        {
            var viewer = ViewerIdentity.TikTok(chat.User);
            // El historial que TikTok manda al reconectar no debe volver a ejecutar comandos.
            if (!_router.Accept("tt:chat", chat.Common?.MsgId.ToString(), chat.Common?.CreateTime ?? 0,
                    LiveEffectRouter.ChatMaxAge, $"Comentario de {viewer.Label}"))
            {
                return;
            }

            // Bloqueado: ni comandos.
            if (_guard.IsBlocked(viewer))
            {
                return;
            }

            if (_probe.IsReplay(chat.Common?.CreateTime ?? 0, isGift: false) && _probe.ReplayedChats % 10 == 1)
            {
                BridgeLog.Info($"TikTok reenvió comentarios de antes de reconectar (van {_probe.ReplayedChats}).");
            }

            var comment = chat.Comment ?? "";
            _router.HandleChat(viewer, comment, ct);
        };

#if DEBUG
        // Catch-all: feed every raw event to the diagnostic sink.
        if (_diagnostics != null)
            client.OnEvent += diagEvt => _diagnostics.Record(diagEvt, LivePortIds.TikTok);
#endif

        await client.RunAsync(ct).ConfigureAwait(false);
    }
}
