using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using HiveShock.Configuration;
using HiveShock.Hosting;
using HiveShock.Input;
using HiveShock.Live;
using HiveShock.Logging;

namespace HiveShock.Networking;

public sealed class GameTcpClient
{
    private readonly BridgeOptions _options;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private long _earliestNextSendMs;

    public GameTcpClient(BridgeOptions options) => _options = options;

    /// <summary>Tiempo máximo que el despachador reintenta un efecto cuando el juego no responde.</summary>
    public TimeSpan RetryWindow => _options.GameRetryWindow;

    public async Task SendAsync(IReadOnlyDictionary<string, object?> command, CancellationToken ct)
    {
        var line = JsonSerializer.Serialize(command, JsonDefaults.Options) + "\n";

        await _sendLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await WaitForGapAsync(ct).ConfigureAwait(false);

            if (_options.DryRun)
            {
                BridgeLog.Info($"Dry-run {line.TrimEnd()}");
                MarkSent();
                return;
            }

            using var client = new TcpClient();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(_options.GameConnectTimeout);

            try
            {
                await client.ConnectAsync(_options.GameHost, _options.GamePort, timeoutCts.Token)
                    .ConfigureAwait(false);
                var stream = client.GetStream();
                var bytes = Encoding.UTF8.GetBytes(line);
                await stream.WriteAsync(bytes, timeoutCts.Token).ConfigureAwait(false);
                await stream.FlushAsync(timeoutCts.Token).ConfigureAwait(false);
                MarkSent();
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new TimeoutException(
                    $"Timeout juego {_options.GameHost}:{_options.GamePort}");
            }
            catch (Exception ex) when (ex is SocketException or IOException)
            {
                // Conectar falla con SocketException; si el juego corta durante el envío, NetworkStream da IOException.
                throw new InvalidOperationException($"Juego: {ex.Message}", ex);
            }
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public Task SendActionAsync(string action, CancellationToken ct = default) =>
        SendAsync(new Dictionary<string, object?> { ["action"] = action }, ct);

    private async Task WaitForGapAsync(CancellationToken ct)
    {
        var gapMs = _options.EffectGapMs;
        if (gapMs <= 0)
        {
            return;
        }

        var wait = _earliestNextSendMs - Environment.TickCount64;
        if (wait > 0)
        {
            await Task.Delay((int)Math.Min(wait, int.MaxValue), ct).ConfigureAwait(false);
        }
    }

    private void MarkSent()
    {
        var gapMs = _options.EffectGapMs;
        _earliestNextSendMs = gapMs > 0
            ? Environment.TickCount64 + gapMs
            : 0;
    }
}

public sealed class EffectDispatcher : IDisposable
{
    private readonly Channel<EffectWorkItem> _channel = Channel.CreateUnbounded<EffectWorkItem>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    private readonly EffectCatalog _effects;
    private readonly GameTcpClient _game;
    private readonly ViewerGuard? _guard;
    private readonly KeyMacroRunner? _keys;
    private readonly SystemEffectService? _system;
    private readonly GiftLedger? _ledger;
    private int _pendingChat;
    private int _generation;

    public EffectDispatcher(
        EffectCatalog effects,
        GameTcpClient game,
        ViewerGuard? guard = null,
        KeyMacroRunner? keys = null,
        SystemEffectService? system = null,
        GiftLedger? ledger = null)
    {
        _ledger = ledger;
        _system = system;
        _effects = effects;
        _game = game;
        _guard = guard;
        _keys = keys;
        if (_guard != null)
        {
            _guard.PausedChanged += OnPausedChanged;
        }
    }

    public void Dispose()
    {
        if (_guard != null)
        {
            _guard.PausedChanged -= OnPausedChanged;
        }
    }

    /// <summary>Al pausar, lo que ya estaba en cola no debe llegar al juego.</summary>
    private void OnPausedChanged(bool paused)
    {
        if (paused)
        {
            _ledger?.DiscardAllPending();
            DiscardPending();
            _keys?.CancelAll();
        }
    }

    /// <summary>
    /// Descarta lo que aún espera turno (no lo que ya se está enviando). Se marca por generación en vez de
    /// vaciar el canal: tiene un solo lector y vaciarlo desde otro hilo no es seguro.
    /// </summary>
    public void DiscardPending() => Interlocked.Increment(ref _generation);

    public int PendingChat => Volatile.Read(ref _pendingChat);

    /// <summary>
    /// Re-encola los efectos que se aceptaron en una sesión anterior y no llegaron al juego (cierre, crasheo).
    /// Solo vuelven los del juego y los que aún no caducaron; nunca efectos del sistema ni macros de teclas.
    /// </summary>
    public int ReplayPending(TimeSpan maxAge)
    {
        if (_ledger is null)
        {
            return 0;
        }

        var replayed = 0;
        foreach (var item in _ledger.TakeReplayable(maxAge))
        {
            if (SystemEffectIds.IsSystemEffect(item.EffectId) || _effects.TryGetMacro(item.EffectId, out _))
            {
                _ledger.MarkDiscarded(item.Id);
                continue;
            }

            var cmd = _effects.Resolve(item.EffectId, item.User, item.Params);
            if (cmd is null)
            {
                _ledger.MarkDiscarded(item.Id);
                continue;
            }

            if (item.FromChat)
            {
                Interlocked.Increment(ref _pendingChat);
            }

            var generation = Volatile.Read(ref _generation);
            if (!_channel.Writer.TryWrite(new EffectWorkItem(item.EffectId, item.User, item.Reason, cmd, item.FromChat, generation, item.Id)))
            {
                if (item.FromChat)
                {
                    Interlocked.Decrement(ref _pendingChat);
                }

                continue;
            }

            replayed++;
        }

        if (replayed > 0)
        {
            BridgeLog.Warn($"Recuperados {replayed} efecto(s) que no llegaron al juego en la sesión anterior.");
        }

        return replayed;
    }

    /// <summary>
    /// Encola varios efectos de un mismo disparador, en orden. Los que no esperan salen ya, uno tras otro; a partir
    /// del primero con espera, el resto se programa aparte para no frenar a los demás espectadores. Si entre medias
    /// se pausan los efectos o se cancela, lo que faltaba se descarta.
    /// </summary>
    /// <param name="tracker">Si se da, recibe el resultado de cada efecto (uno por elemento de <paramref name="items"/>).</param>
    public void EnqueueSequence(
        IReadOnlyList<PlannedEffect> items,
        string? user,
        CancellationToken ct = default,
        bool fromChat = false,
        PlanTracker? tracker = null)
    {
        var generation = Volatile.Read(ref _generation);
        var index = 0;
        for (; index < items.Count && items[index].Step.DelayMs <= 0; index++)
        {
            var now = items[index];
            EnqueueAsync(now.Step.EffectId, user, now.Reason, ct, fromChat, now.Step.Params, tracker).FireAndLog("Efecto en cola");
        }

        if (index >= items.Count)
        {
            return;
        }

        var later = items.Skip(index).ToList();
        _ = Task.Run(async () =>
        {
            // Cuántos de «later» no llegaron a encolarse: si se corta la cadena, cuentan como descartados.
            var pending = later.Count;
            try
            {
                foreach (var item in later)
                {
                    if (item.Step.DelayMs > 0)
                    {
                        await Task.Delay(item.Step.DelayMs, ct).ConfigureAwait(false);
                    }

                    if (generation != Volatile.Read(ref _generation))
                    {
                        BridgeLog.Info($"Descartado {item.Step.EffectId} <- {user ?? "anon"} ({item.Reason}): efectos en pausa", Activity.Of(Activity.DiscardedPaused));
                        return;
                    }

                    pending--;
                    await EnqueueAsync(item.Step.EffectId, user, item.Reason, ct, fromChat, item.Step.Params, tracker)
                        .ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Desconectar cancela lo que quedaba por salir.
            }
            catch (Exception ex)
            {
                BridgeLog.Error($"Efectos en cadena: {ex.Message}");
            }
            finally
            {
                tracker?.ReportDiscarded(pending);
            }
        }, CancellationToken.None);
    }

    public async ValueTask EnqueueAsync(
        string effectId,
        string? user,
        string reason,
        CancellationToken ct = default,
        bool fromChat = false,
        IReadOnlyDictionary<string, double>? paramOverrides = null,
        PlanTracker? tracker = null)
    {
        if (SystemEffectIds.IsSystemEffect(effectId) && _effects.Contains(effectId))
        {
            if (_system is null)
            {
                BridgeLog.Warn($"«{effectId}» es un efecto del sistema pero no hay servicio activo.");
            }
            else
            {
                _system.Trigger(effectId, user, reason);
            }

            tracker?.Report(_system is not null);
            return;
        }

        if (_effects.TryGetMacro(effectId, out var macro))
        {
            // Las teclas no van al juego por TCP: las ejecuta su propio runner (cola y solape propios).
            if (_keys is null)
            {
                BridgeLog.Warn($"«{effectId}» es una macro de teclas pero no hay runner de teclas activo.");
            }
            else
            {
                _keys.Enqueue(macro, user, reason);
            }

            tracker?.Report(_keys is not null);
            return;
        }

        var cmd = _effects.Resolve(effectId, user, paramOverrides);
        if (cmd is null)
        {
            BridgeLog.Warn($"Efecto desconocido: {effectId}");
            tracker?.Report(false);
            return;
        }

        if (fromChat)
        {
            Interlocked.Increment(ref _pendingChat);
        }

        var pendingId = _ledger?.AddPending(effectId, user, reason, fromChat, paramOverrides);
        try
        {
            var generation = Volatile.Read(ref _generation);
            await _channel.Writer.WriteAsync(
                    new EffectWorkItem(effectId, user, reason, cmd, fromChat, generation, pendingId, tracker), ct)
                .ConfigureAwait(false);
        }
        catch
        {
            tracker?.Report(false);
            _ledger?.MarkDiscarded(pendingId);
            if (fromChat)
            {
                Interlocked.Decrement(ref _pendingChat);
            }

            throw;
        }
    }

    public async Task RunAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var item in _channel.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                try
                {
                    if (item.Generation != Volatile.Read(ref _generation))
                    {
                        BridgeLog.Info($"Descartado {item.EffectId} <- {item.User ?? "anon"} ({item.Reason}): efectos en pausa", Activity.Of(Activity.DiscardedPaused));
                        _ledger?.MarkDiscarded(item.PendingId);
                        item.Tracker?.Report(false);
                        continue;
                    }

                    if (!await SendWithRetryAsync(item, ct).ConfigureAwait(false))
                    {
                        _ledger?.MarkDiscarded(item.PendingId);
                        item.Tracker?.Report(false);
                        continue;
                    }

                    _ledger?.MarkDelivered(item.PendingId);
                    BridgeLog.Info($"OK {item.EffectId} <- {item.User ?? "anon"} ({item.Reason})");
                    item.Tracker?.Report(true);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    // Desconexión con el efecto a medias: queda pendiente en el ledger; quien siga el plan
                    // (p. ej. un canje de Twitch) lo resuelve al parar.
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _ledger?.MarkDiscarded(item.PendingId);
                    item.Tracker?.Report(false);
                    BridgeLog.Error($"Fallo {item.EffectId}: {ex.Message}");
                }
                finally
                {
                    if (item.FromChat)
                    {
                        Interlocked.Decrement(ref _pendingChat);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Desconectar cancela el lector del canal a propósito.
        }
    }

    /// <summary>
    /// Entrega el efecto; si el juego no está disponible reintenta con espera creciente (1 s → 10 s) hasta
    /// <see cref="GameTcpClient.RetryWindow"/>. Mantiene el orden: lo que viene detrás espera. Devuelve false si se
    /// descartó porque los efectos se pusieron en pausa mientras tanto.
    /// </summary>
    private async Task<bool> SendWithRetryAsync(EffectWorkItem item, CancellationToken ct)
    {
        var window = _game.RetryWindow;
        var started = Environment.TickCount64;
        var delayMs = 1000;
        var warned = false;

        while (true)
        {
            try
            {
                await _game.SendAsync(item.Command, ct).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex) when ((ex is TimeoutException || ex is InvalidOperationException) &&
                                       window > TimeSpan.Zero)
            {
                if (item.Generation != Volatile.Read(ref _generation))
                {
                    BridgeLog.Info($"Descartado {item.EffectId} <- {item.User ?? "anon"} ({item.Reason}): efectos en pausa", Activity.Of(Activity.DiscardedPaused));
                    return false;
                }

                if (Environment.TickCount64 - started >= window.TotalMilliseconds)
                {
                    throw;
                }

                if (!warned)
                {
                    warned = true;
                    BridgeLog.Warn(
                        $"Juego no disponible ({ex.Message}); reintentando {item.EffectId} <- {item.User ?? "anon"} " +
                        $"hasta {window.TotalMinutes:0.#} min");
                }

                await Task.Delay(delayMs, ct).ConfigureAwait(false);
                delayMs = Math.Min(delayMs * 2, 10_000);
            }
        }
    }

    private sealed record EffectWorkItem(
        string EffectId,
        string? User,
        string Reason,
        Dictionary<string, object?> Command,
        bool FromChat,
        int Generation,
        string? PendingId = null,
        PlanTracker? Tracker = null);
}

public sealed class TestServer
{
    private readonly BridgeOptions _options;
    private readonly EffectCatalog _effects;
    private readonly EffectDispatcher _dispatcher;

    public TestServer(BridgeOptions options, EffectCatalog effects, EffectDispatcher dispatcher)
    {
        _options = options;
        _effects = effects;
        _dispatcher = dispatcher;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        var listener = new TcpListener(System.Net.IPAddress.Loopback, _options.TestPort);
        listener.Start();
        BridgeLog.Info($"Pruebas escuchando 127.0.0.1:{_options.TestPort}", Activity.Of(Activity.TestReady));

        try
        {
            while (!ct.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                Task.Run(() => HandleClientAsync(client, ct), CancellationToken.None).FireAndLog("Cliente del juego");
            }
        }
        catch (OperationCanceledException)
        {
            // Desconectar
        }
        finally
        {
            listener.Stop();
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        BridgeLog.Info("Pruebas: cliente conectado");
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                var buffer = new byte[8192];
                // Decoder con estado: un carácter de varios bytes (ñ, emoji) puede llegar partido entre dos lecturas.
                var decoder = Encoding.UTF8.GetDecoder();
                var chars = new char[Encoding.UTF8.GetMaxCharCount(buffer.Length)];
                var pending = new StringBuilder();

                while (!ct.IsCancellationRequested)
                {
                    var read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false);
                    if (read == 0)
                    {
                        break;
                    }

                    var charCount = decoder.GetChars(buffer, 0, read, chars, 0, flush: false);
                    pending.Append(chars, 0, charCount);
                    var text = pending.ToString();
                    var parts = text.Split(['\n', '\0']);
                    pending.Clear();
                    if (!text.EndsWith('\n') && !text.EndsWith('\0') && parts.Length > 0)
                    {
                        pending.Append(parts[^1]);
                        parts = parts[..^1];
                    }

                    foreach (var raw in parts)
                    {
                        if (string.IsNullOrWhiteSpace(raw))
                        {
                            continue;
                        }

                        await ProcessMessageAsync(stream, raw.Trim(), ct).ConfigureAwait(false);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                BridgeLog.Error($"Pruebas: {ex.Message}");
            }
            finally
            {
                BridgeLog.Info("Pruebas: cliente desconectado");
            }
        }
    }

    private async Task ProcessMessageAsync(NetworkStream stream, string raw, CancellationToken ct)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(raw);
        }
        catch
        {
            return;
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (!root.TryGetProperty("code", out var codeEl) || codeEl.ValueKind != JsonValueKind.String)
            {
                if (root.TryGetProperty("id", out var idOnly))
                {
                    await WriteReplyAsync(stream, new { id = JsonElementToObject(idOnly), status = 0 }, ct)
                        .ConfigureAwait(false);
                }

                return;
            }

            var code = codeEl.GetString() ?? "";
            object? id = root.TryGetProperty("id", out var idEl) ? JsonElementToObject(idEl) : null;
            var viewer = root.TryGetProperty("viewer", out var viewerEl) && viewerEl.ValueKind == JsonValueKind.String
                ? viewerEl.GetString()
                : null;

            if (!_effects.Contains(code))
            {
                BridgeLog.Warn($"Pruebas: efecto desconocido: {code}");
                await WriteReplyAsync(stream, new { id, status = 1 }, ct).ConfigureAwait(false);
                return;
            }

            try
            {
                await _dispatcher.EnqueueAsync(code, viewer, "Pruebas", ct).ConfigureAwait(false);
                await WriteReplyAsync(stream, new { id, status = 0 }, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                BridgeLog.Error($"Pruebas: {ex.Message}");
                await WriteReplyAsync(stream, new { id, status = 1 }, ct).ConfigureAwait(false);
            }
        }
    }

    private static async Task WriteReplyAsync(NetworkStream stream, object payload, CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, JsonDefaults.Options) + "\0");
        await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
    }

    private static object? JsonElementToObject(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString(),
        JsonValueKind.Number when el.TryGetInt64(out var l) => l,
        JsonValueKind.Number => el.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => el.GetRawText(),
    };
}
