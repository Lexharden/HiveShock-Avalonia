using System.Collections.Concurrent;
using HiveShock.Configuration;
using HiveShock.Hosting;
using HiveShock.Localization;
using HiveShock.Logging;
using HiveShock.Networking;
using TikTokLive.Helpers;
using TikTokLive.Proto;

namespace HiveShock.Live;

/// <summary>Traduce eventos de cualquier port a efectos del juego. Copy de logs estable para la UI.</summary>
public sealed class LiveEffectRouter : IDisposable
{
    private readonly BridgeOptions _options;
    private readonly EffectCatalog _effects;
    private readonly GiftConfigStore _gifts;
    private readonly GiftCatalogStore _catalog;
    private readonly EffectDispatcher _dispatcher;
    private readonly OverlayNotifier _overlay;
    private readonly GiftGoalBank _goals;
    private readonly ViewerGuard _guard;
    private readonly GiftStreakTracker _streaks = new();
    private readonly object _streakGate = new();
    private readonly Timer _streakFlushTimer;
    private readonly ChatCommandGate _chatGate = new();
    private readonly GiftLedger _ledger;
    private readonly bool _ownsLedger;
    private long _lagLogTicks;
    private long _minLagMs = long.MaxValue;
    private readonly FollowGate _followGate;
    private readonly bool _ownsFollowGate;
    private long _followIgnored;
    private long _followIgnoredLogTicks;
    private long _guardDenied;
    private long _guardDeniedLogTicks;
    private int _followUnidentifiedWarned;
    private readonly ConcurrentDictionary<string, byte> _seenUnmapped = new();
    private readonly ITwitchRedemptionSink? _redemptions;
    private long _likeBucket;

    public LiveEffectRouter(
        BridgeOptions options,
        EffectCatalog effects,
        GiftConfigStore gifts,
        GiftCatalogStore catalog,
        EffectDispatcher dispatcher,
        OverlayNotifier overlay,
        GiftGoalBank goals,
        ViewerGuard guard,
        FollowGate? followGate = null,
        GiftLedger? ledger = null,
        ITwitchRedemptionSink? redemptions = null)
    {
        _redemptions = redemptions;
        _ownsLedger = ledger == null;
        _ledger = ledger ?? new GiftLedger();
        _options = options;
        _effects = effects;
        _gifts = gifts;
        _catalog = catalog;
        _dispatcher = dispatcher;
        _overlay = overlay;
        _goals = goals;
        _guard = guard;
        _ownsFollowGate = followGate == null;
        _followGate = followGate ?? new FollowGate();
        _streakFlushTimer = new Timer(
            _ => FlushStaleStreaks(),
            null,
            GiftStreakTracker.PremiumComboIdleTimeout,
            TimeSpan.FromMilliseconds(150));
    }

    public void Dispose()
    {
        _streakFlushTimer.Dispose();
        if (_ownsLedger)
        {
            _ledger.Dispose();
        }

        if (_ownsFollowGate)
        {
            _followGate.Dispose();
        }
    }

    public void HandleChat(ViewerIdentity viewerId, string text, CancellationToken ct)
    {
        var portId = viewerId.PortId;
        if (_options.CaptureOnly)
        {
            return;
        }

        var cfg = string.Equals(portId, LivePortIds.Twitch, StringComparison.OrdinalIgnoreCase)
            ? _gifts.Snapshot.TwitchChat
            : _gifts.Snapshot.Chat;
        if (!cfg.Enabled)
        {
            return;
        }

        var prefix = cfg.Prefix ?? "!";
        var body = (text ?? "").Trim();
        if (body.Length == 0)
        {
            return;
        }

        if (!string.IsNullOrEmpty(prefix) && !body.StartsWith(prefix, StringComparison.Ordinal))
        {
            return;
        }

        if (!string.IsNullOrEmpty(prefix))
        {
            body = body[prefix.Length..];
        }

        var command = body.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault()
            ?.ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(command) || !cfg.Commands.TryGetValue(command, out var effectId)
            || string.IsNullOrWhiteSpace(effectId))
        {
            // Sin comando, o con «Ninguno»: no hace nada ni gasta el tiempo de espera del espectador.
            return;
        }

        var viewer = Viewer(viewerId.Label);
        if (!Admit(viewerId, LocText.Of("viewer_what.chat", prefix + command)))
        {
            return;
        }

        var key = ChatCommandGate.ViewerKey(portId, viewerId.StableKey);
        var admit = _chatGate.TryAdmit(key, cfg.CooldownSec, cfg.GlobalGapSec, _dispatcher.PendingChat);
        if (!admit.Allowed)
        {
            LogChatDenied(admit, viewer, prefix, command);
            return;
        }

        var chatPlan = cfg.PlanFor(command, effectId);
        BridgeLog.Info($"Chat {viewer} {prefix}{command} -> {chatPlan.Describe()}", Activity.Of(Activity.Chat, viewer, prefix + command, chatPlan.Describe()));
        EnqueuePlan(chatPlan, viewer, $"Chat {prefix}{command}", ct, fromChat: true);
    }

    /// <summary>
    /// Pregunta al guardián si este espectador puede activar un efecto (y lo anota para poder bloquearlo
    /// desde Moderación). Falso si está bloqueado o los efectos están en pausa.
    /// </summary>
    private bool Admit(ViewerIdentity viewer, LocText what)
    {
        var verdict = _guard.Check(viewer, what);
        if (verdict == ViewerVerdict.Allowed)
        {
            return true;
        }

        NoteDenied(verdict, viewer, what, record: false);
        return false;
    }

    /// <summary>El log se agrupa (una línea cada 5 s con el total) para que un spam no lo inunde.</summary>
    private void NoteDenied(ViewerVerdict verdict, ViewerIdentity viewer, LocText what, bool record = true)
    {
        if (record)
        {
            _guard.Record(viewer, what, verdict);
        }

        var count = Interlocked.Increment(ref _guardDenied);
        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _guardDeniedLogTicks);
        if (now - last < 5_000 || Interlocked.CompareExchange(ref _guardDeniedLogTicks, now, last) != last)
        {
            return;
        }

        Interlocked.Exchange(ref _guardDenied, 0);
        BridgeLog.Info(verdict == ViewerVerdict.Blocked
            ? $"Bloqueado: {count} evento(s) de espectadores bloqueados ignorados (último: {viewer.Label}, {what.Spanish})"
            : $"Pausado: {count} evento(s) ignorados con los efectos en pausa (último: {viewer.Label}, {what.Spanish})", Activity.Of(verdict == ViewerVerdict.Blocked ? Activity.IgnoredBlocked : Activity.IgnoredPaused));
    }

    private static void LogChatDenied(ChatAdmitResult admit, string viewer, string prefix, string command)
    {
        if (!admit.Log)
        {
            return;
        }

        if (admit.Kind == ChatAdmitKind.Cooldown)
        {
            var who = string.IsNullOrEmpty(viewer) ? "alguien" : viewer;
            BridgeLog.Info($"Chat {who} {prefix}{command} — espera {admit.RetrySec}s", Activity.Of(Activity.ChatWait, who, admit.RetrySec));
            return;
        }

        BridgeLog.Info("Chat saturado, se omiten comandos", Activity.Of(Activity.ChatFlood));
    }

    public void HandleFollow(ViewerIdentity viewerId, CancellationToken ct)
    {
        if (_options.CaptureOnly)
        {
            return;
        }

        // Bloqueado: ni efecto, ni se anota como seguidor.
        if (_guard.IsBlocked(viewerId))
        {
            NoteDenied(ViewerVerdict.Blocked, viewerId, LocText.Of("viewer_what.follow"));
            return;
        }

        var isTwitch = string.Equals(viewerId.PortId, LivePortIds.Twitch, StringComparison.OrdinalIgnoreCase);
        var user = Viewer(viewerId.Label);
        if (_gifts.Snapshot.Follow.OncePerUser)
        {
            // Aunque los efectos estén en pausa se anota: seguir y dejar de seguir durante la pausa no
            // debe valer un efecto al reanudar.
            var channel = isTwitch ? _options.TwitchUserLogin : _options.TikTokUniqueId;
            switch (_followGate.Admit(viewerId, channel))
            {
                case FollowAdmitKind.Duplicate:
                    LogFollowIgnored();
                    return;
                case FollowAdmitKind.Unidentified:
                    WarnFollowUnidentified(viewerId);
                    break;
            }
        }

        _overlay.Alert("follow", user);

        var followPlan = (isTwitch ? _gifts.Snapshot.TwitchFollow : _gifts.Snapshot.Follow).EffectivePlan;
        if (followPlan.IsEmpty)
        {
            return;
        }

        if (!Admit(viewerId, LocText.Of("viewer_what.follow")))
        {
            return;
        }

        BridgeLog.Info($"Follow {user} -> {followPlan.Describe()}", Activity.Of(Activity.Follow, user, followPlan.Describe()));
        EnqueuePlan(followPlan, user, "Follow", ct);
    }

    /// <summary>Sin id ni @usuario no se puede recordar a nadie: el aviso sale una vez para no inundar el log.</summary>
    private void WarnFollowUnidentified(ViewerIdentity viewer)
    {
        if (Interlocked.Exchange(ref _followUnidentifiedWarned, 1) == 0)
        {
            BridgeLog.Warn(
                $"Follow de {viewer.Label} sin id ni @usuario: no se puede evitar que repita el efecto. " +
                "Avisa si pasa seguido.");
        }
    }

    /// <summary>Un follow repetido no dispara nada; el log se agrupa para no inundar la actividad.</summary>
    private void LogFollowIgnored()
    {
        var count = Interlocked.Increment(ref _followIgnored);
        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _followIgnoredLogTicks);
        if (now - last < 10_000 || Interlocked.CompareExchange(ref _followIgnoredLogTicks, now, last) != last)
        {
            return;
        }

        BridgeLog.Info($"Follow repetido ignorado (ya disparó antes) · {count} en total", Activity.Of(Activity.FollowRepeat, count));
    }

    /// <param name="message">Lo que escribió con el cheer (para la alerta; sin uso en los efectos).</param>
    public void HandleCheer(ViewerIdentity viewerId, int bits, CancellationToken ct, string message = "")
    {
        if (_options.CaptureOnly || bits <= 0)
        {
            return;
        }

        // Bloqueado: nada de lo suyo cuenta (ni efecto, ni meta, ni alerta).
        if (_guard.IsBlocked(viewerId))
        {
            NoteDenied(ViewerVerdict.Blocked, viewerId, LocText.Of("viewer_what.bits", bits));
            return;
        }

        var viewer = viewerId.IsIdentified || viewerId.Name.Length > 0 ? Viewer(viewerId.Label) : "Anónimo";

        var match = _gifts.Snapshot.TwitchBits
            .Where(b => bits >= b.Min && !string.IsNullOrWhiteSpace(b.Effect))
            .MaxBy(b => b.Min);

        // La alerta y el panel de bits salen siempre, tenga o no efecto en este juego (como los seguidores); si lo
        // tiene, la alerta dice cuál.
        _overlay.Twitch(HiveShock.Overlays.TwitchOverlayKinds.Bits, viewer, bits, null, message,
            HiveShock.Overlays.TwitchEffectMenu.Name(match?.OverlayName, match?.EffectivePlan, _effects));
        if (match == null)
        {
            return;
        }

        if (!Admit(viewerId, LocText.Of("viewer_what.bits", bits)))
        {
            return;
        }

        BridgeLog.Info($"Bits {viewer} x{bits} -> {match.EffectivePlan.Describe()}", Activity.Of(Activity.Bits, viewer, bits, match.EffectivePlan.Describe()));
        EnqueuePlan(match.EffectivePlan, viewer, $"Bits x{bits}", ct);
    }

    /// <summary>
    /// Canje de una recompensa de puntos del canal de Twitch. Si la recompensa la creó HiveShock, el canje se completa
    /// cuando el efecto llega al juego y, si no puede salir (pausa, bloqueado, sin efecto, juego caído), se devuelven
    /// los puntos. Las del panel de Twitch solo se pueden atender: sus puntos se gastan pase lo que pase.
    /// </summary>
    public void HandleTwitchRedemption(ViewerIdentity viewerId, TwitchRedemption redemption, CancellationToken ct)
    {
        if (_options.CaptureOnly)
        {
            return;
        }

        var title = string.IsNullOrWhiteSpace(redemption.RewardTitle) ? redemption.RewardId : redemption.RewardTitle.Trim();
        var what = LocText.Of("viewer_what.reward", title);
        var user = Viewer(viewerId.Label);
        var managed = _redemptions?.IsManaged(redemption.RewardId) == true;

        void Refund(string reason)
        {
            if (managed)
            {
                _redemptions!.Resolve(redemption, user, fulfilled: false, reason);
            }
        }

        // Bloqueado: nada de lo suyo cuenta.
        if (_guard.IsBlocked(viewerId))
        {
            NoteDenied(ViewerVerdict.Blocked, viewerId, what);
            Refund("espectador bloqueado");
            return;
        }

        var rule = _gifts.Snapshot.MatchReward(redemption.RewardId, redemption.RewardTitle);

        // Alerta y panel de canjes: cualquier recompensa, también las que no tienen efecto en HiveShock.
        _overlay.Twitch(HiveShock.Overlays.TwitchOverlayKinds.Redeem, user, redemption.Cost, title, redemption.UserInput,
            HiveShock.Overlays.TwitchEffectMenu.Name(rule?.OverlayName, rule?.EffectivePlan, _effects));
        if (rule == null || rule.EffectivePlan.IsEmpty)
        {
            // Una recompensa sin efecto en HiveShock (p. ej. «Hidratarse») es normal: se anota una vez por recompensa.
            if (_seenUnmapped.TryAdd("tw-reward|" + redemption.RewardId, 0))
            {
                BridgeLog.Info($"Recompensa «{title}» canjeada sin efecto en HiveShock (se ignora).", Activity.Of(Activity.RewardNoEffect, title));
            }

            Refund("no tiene efecto en este juego");
            return;
        }

        if (!Admit(viewerId, what))
        {
            Refund("efectos en pausa");
            return;
        }

        var plan = rule.EffectivePlan;
        BridgeLog.Info($"Recompensa {user} «{title}» ({redemption.Cost} puntos) -> {plan.Describe()}", Activity.Of(Activity.Reward, user, title, plan.Describe()));
        var tracker = managed ? _redemptions!.Begin(redemption, user, plan.Steps.Count) : null;
        EnqueuePlan(plan, user, what.Spanish, ct, tracker: tracker);
    }

    /// <summary>
    /// Canjes que siguen pendientes en Twitch tras un corte o un cierre (solo de recompensas de HiveShock). Los que ya
    /// se atendieron (sus efectos vuelven solos del registro) se completan; los demasiado viejos devuelven los puntos;
    /// el resto se atiende ahora. Devuelve cuántos se lanzaron.
    /// </summary>
    public int RecoverTwitchRedemptions(IEnumerable<TwitchPendingRedemption> pending, CancellationToken ct)
    {
        if (_redemptions == null)
        {
            return 0;
        }

        var launched = 0;
        var now = DateTimeOffset.UtcNow;
        foreach (var p in pending)
        {
            // Con su plan aún en marcha (corte breve en esta misma sesión): ya se resolverá al terminar.
            if (_redemptions.IsPending(p.Redemption.Id))
            {
                continue;
            }

            var user = Viewer(string.IsNullOrWhiteSpace(p.DisplayName) ? p.Login : p.DisplayName);
            if (!_ledger.TryClaim("tw:" + TwitchEventSubClient.RedemptionKey(p.Redemption.Id)))
            {
                _redemptions.Resolve(p.Redemption, user, fulfilled: true, "");
                continue;
            }

            if (now - p.RedeemedAt > GiftMaxAge)
            {
                _redemptions.Resolve(p.Redemption, user, fulfilled: false, "llegó mientras HiveShock no estaba conectado");
                continue;
            }

            HandleTwitchRedemption(ViewerIdentity.Twitch(p.UserId, p.Login, p.DisplayName), p.Redemption, ct);
            launched++;
        }

        return launched;
    }

    public void HandleShare(ViewerIdentity viewerId, CancellationToken ct)
    {
        if (_options.CaptureOnly)
        {
            return;
        }

        var sharePlan = _gifts.Snapshot.Share.EffectivePlan;
        if (sharePlan.IsEmpty)
        {
            return;
        }

        if (!Admit(viewerId, LocText.Of("viewer_what.share")))
        {
            return;
        }

        var user = Viewer(viewerId.Label);
        BridgeLog.Info($"Share {user} -> {sharePlan.Describe()}", Activity.Of(Activity.Share, user, sharePlan.Describe()));
        EnqueuePlan(sharePlan, user, "Share", ct);
    }

    public void HandleLike(ViewerIdentity viewerId, int likeCount, CancellationToken ct)
    {
        if (_options.CaptureOnly)
        {
            return;
        }

        var cfg = _gifts.Snapshot.Likes;
        if (cfg.Every <= 0 || string.IsNullOrWhiteSpace(cfg.Effect))
        {
            return;
        }

        // Los likes son de a cientos por segundo: no se anotan uno a uno, solo cuando llegan a disparar.
        // Bloqueado o en pausa, ni siquiera suman al contador (si no, saldría todo junto al reanudar).
        if (_guard.Evaluate(viewerId) != ViewerVerdict.Allowed)
        {
            return;
        }

        var added = likeCount > 0 ? likeCount : 1;
        Interlocked.Add(ref _likeBucket, added);
        while (true)
        {
            var current = Interlocked.Read(ref _likeBucket);
            if (current < cfg.Every)
            {
                break;
            }

            if (Interlocked.CompareExchange(ref _likeBucket, current - cfg.Every, current) == current)
            {
                var user = Viewer(viewerId.Label);
                _guard.Record(viewerId, LocText.Of("viewer_what.likes", cfg.Every), ViewerVerdict.Allowed);
                BridgeLog.Info($"Likes {user} x{cfg.Every} -> {cfg.EffectivePlan.Describe()}", Activity.Of(Activity.Likes, user, cfg.Every, cfg.EffectivePlan.Describe()));
                EnqueuePlan(cfg.EffectivePlan, user, $"{cfg.Every} likes", ct);
            }
        }
    }

    /// <summary>Los comentarios de chat son efímeros: uno más viejo que esto (p. ej. el historial al reconectar) no ejecuta comandos.</summary>
    public static readonly TimeSpan ChatMaxAge = TimeSpan.FromSeconds(60);

    /// <summary>Un regalo se ejecuta si llegó dentro de la ventana de reintento del juego (mínimo 2 min).</summary>
    private TimeSpan GiftMaxAge => TimeSpan.FromSeconds(Math.Max(120, _options.GameRetryWindow.TotalSeconds));

    /// <summary>
    /// Deja pasar un mensaje solo si es nuevo (no visto antes) y no es demasiado viejo. <paramref name="messageId"/> 0 o vacío
    /// no se puede deduplicar y pasa. <paramref name="createTimeMs"/> es la marca de tiempo del mensaje en ms o s (0 = desconocida).
    /// </summary>
    public bool Accept(string source, string? messageId, long createTimeMs, TimeSpan maxAge, string what)
    {
        if (createTimeMs > 0)
        {
            var created = createTimeMs > 100_000_000_000 ? createTimeMs : createTimeMs * 1000;
            var lagMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - created;
            // El reloj de este equipo puede ir adelantado o atrasado respecto a TikTok/Twitch: la edad se mide contra el
            // menor retraso visto (el de un mensaje en vivo), así un reloj desfasado no descarta regalos buenos.
            long known;
            while (lagMs < (known = Interlocked.Read(ref _minLagMs)) && Interlocked.CompareExchange(ref _minLagMs, lagMs, known) != known)
            {
            }

            var age = TimeSpan.FromMilliseconds(Math.Max(0, lagMs - Math.Min(lagMs, Interlocked.Read(ref _minLagMs))));
            if (age > maxAge)
            {
                _ledger.NoteTooOld();
                BridgeLog.Warn($"{what} ignorado: llegó con {age.TotalSeconds:0} s de retraso (más que el máximo de {maxAge.TotalSeconds:0} s).");
                return false;
            }

            if (age > TimeSpan.FromSeconds(20) && Environment.TickCount64 - Interlocked.Read(ref _lagLogTicks) > 5000)
            {
                Interlocked.Exchange(ref _lagLogTicks, Environment.TickCount64);
                BridgeLog.Info($"{what} con {age.TotalSeconds:0} s de retraso (¿reenviado tras un corte?).");
            }
        }

        if (string.IsNullOrWhiteSpace(messageId) || messageId == "0")
        {
            return true;
        }

        if (_ledger.TryClaim($"{source}:{messageId}"))
        {
            return true;
        }

        BridgeLog.Info($"{what} repetido ({source}), se ignora.");
        return false;
    }

    /// <summary>
    /// Procesa seguidores de Twitch que llegaron mientras no había conexión (consultados por la API). Solo cuenta los
    /// posteriores a <paramref name="since"/> y los que no se habían visto ya en vivo. Devuelve cuántos se procesaron.
    /// </summary>
    public int RecoverTwitchFollows(IEnumerable<TwitchFollower> followers, DateTimeOffset since, CancellationToken ct)
    {
        var recovered = 0;
        foreach (var f in followers.Where(f => f.FollowedAt >= since).OrderBy(f => f.FollowedAt))
        {
            if (!_ledger.TryClaim("tw:" + TwitchEventSubClient.FollowKey(f.UserId, f.FollowedAtRaw)))
            {
                continue;
            }

            HandleFollow(ViewerIdentity.Twitch(f.UserId, f.Login, f.DisplayName), ct);
            recovered++;
        }

        return recovered;
    }

    public void HandleTikTokGift(WebcastGiftMessage gift, CancellationToken ct)
    {
        if (!Accept("tt:gift", gift.Common?.MsgId.ToString(), gift.Common?.CreateTime ?? 0, GiftMaxAge,
                $"Regalo de {ViewerName(gift.User)}"))
        {
            return;
        }

        var name = gift.GiftDetails?.GiftName ?? "";
        var id = gift.GiftId != 0
            ? gift.GiftId.ToString()
            : gift.GiftDetails?.Id is > 0 ? gift.GiftDetails.Id.ToString() : "";
        var diamondsPer = gift.GiftDetails?.DiamondCount is > 0
            ? gift.GiftDetails.DiamondCount
            : (int?)null;

        if (_catalog.Observe(id, name, diamondsPer))
        {
            BridgeLog.Info($"Catálogo + {(!string.IsNullOrWhiteSpace(name) ? name : id)} id={id} ({diamondsPer ?? 0}d) total={_catalog.Count}");
        }

        GiftStreakEvent streak;
        lock (_streakGate)
        {
            streak = _streaks.Process(gift);
        }

        if (streak.Restarted)
        {
            BridgeLog.Info(
                $"Combo reiniciado por TikTok: {ViewerName(gift.User)} {(!string.IsNullOrWhiteSpace(name) ? name : id)} " +
                $"acumulado x{streak.TotalGiftCount}");
        }

        if (!streak.IsFinal)
        {
            return;
        }

        var user = ViewerName(gift.User);
        var repeat = Math.Max(1, streak.TotalGiftCount);
        var diamonds = streak.TotalDiamondCount;

        ProcessFinalGift(ViewerIdentity.TikTok(gift.User), user, name, id, repeat, diamonds, ct);
    }

    private void FlushStaleStreaks()
    {
        List<PendingStreak> pending;
        lock (_streakGate)
        {
            pending = _streaks.FlushStale();
        }

        foreach (var p in pending)
        {
            BridgeLog.Warn(
                $"Combo sin cierre de TikTok (timeout): {p.ViewerName} " +
                $"{(!string.IsNullOrWhiteSpace(p.GiftName) ? p.GiftName : p.GiftId.ToString())} x{p.TotalGiftCount}");
            ProcessFinalGift(
                ViewerIdentity.TikTok(p.User),
                p.ViewerName,
                p.GiftName,
                p.GiftId != 0 ? p.GiftId.ToString() : "",
                Math.Max(1, p.TotalGiftCount),
                p.TotalDiamondCount,
                CancellationToken.None);
        }
    }

    private void ProcessFinalGift(
        ViewerIdentity viewerId,
        string user,
        string name,
        string id,
        int repeat,
        long diamonds,
        CancellationToken ct)
    {
        var giftLabel = !string.IsNullOrWhiteSpace(name) ? name : id;

        if (_options.CaptureOnly)
        {
            BridgeLog.Info($"Capturado {user} {giftLabel} x{repeat}", Activity.Of(Activity.Captured, giftLabel));
            return;
        }

        // Bloqueado: nada de lo suyo cuenta (ni efecto, ni meta).
        if (_guard.IsBlocked(viewerId))
        {
            NoteDenied(ViewerVerdict.Blocked, viewerId, LocText.Of("viewer_what.gift", giftLabel, repeat));
            return;
        }

        // En pausa el regalo se reconoce pero no suma a metas ni activa efectos.
        if (!Admit(viewerId, LocText.Of("viewer_what.gift", giftLabel, repeat)))
        {
            return;
        }

        _overlay.Alert("gift", Viewer(user), giftLabel, repeat, id);

        var tick = _goals.Contribute(name, id, repeat);
        if (tick != null)
        {
            BridgeLog.Info($"Meta {tick.Label} {tick.Count}/{tick.Need} ({Viewer(user)} +{tick.Added})", Activity.Of(Activity.GoalProgress, tick.Label, tick.Count, tick.Need));
            if (tick.Fired && !tick.Plan.IsEmpty)
            {
                BridgeLog.Info($"Meta {tick.Label} -> {tick.Plan.Describe()}", Activity.Of(Activity.GoalDone, tick.Label, tick.Plan.Describe()));
                EnqueuePlan(tick.Plan, Viewer(user), $"Meta {tick.Label}", ct);
            }

            if (!tick.AlsoInstant)
            {
                return;
            }
        }

        var match = _gifts.ResolveGift(name, id, diamonds);
        if (match == null || string.IsNullOrWhiteSpace(match.EffectId))
        {
            LogUnmapped(name, id, diamonds, repeat);
            return;
        }

        if (repeat < match.MinCount)
        {
            BridgeLog.Info(
                $"Regalo {user} {giftLabel} x{repeat} ({diamonds}d) — hace falta x{match.MinCount}+ (omitido)",
                Activity.Of(Activity.GiftBelowMin, user, giftLabel, match.MinCount));
            return;
        }

        var plan = match.EffectivePlan;
        var planned = PlanExpander.Expand(
            plan, repeat, match.Each, giftLabel, step => PlanExpander.RunsOnlyOnce(_effects, step),
            out var times, out var allOnce, out var truncated);
        var modeLabel = allOnce
            ? "1 vez (singleton)"
            : match.Each ? $"x{times} cada uno" : "1 vez";
        BridgeLog.Info($"Regalo {user} {giftLabel} x{repeat} ({diamonds}d) -> {plan.Describe()} ({modeLabel})", Activity.Of(Activity.Gift, user, giftLabel, repeat, plan.Describe()));
        if (truncated)
        {
            BridgeLog.Warn($"Regalo {giftLabel} x{repeat}: se limitó a {EffectPlan.MaxTotalSteps} efectos.", Activity.Of(Activity.GiftCapped, giftLabel, EffectPlan.MaxTotalSteps));
        }

        _overlay.Notify(giftLabel, id);

        _dispatcher.EnqueueSequence(planned, user, ct);
    }

    /// <summary>Encola los efectos de un disparador, en orden y con sus esperas (un solo efecto = como siempre).</summary>
    private void EnqueuePlan(
        EffectPlan plan,
        string? user,
        string reason,
        CancellationToken ct,
        bool fromChat = false,
        PlanTracker? tracker = null)
    {
        var steps = plan.Steps;
        var planned = steps
            .Select((s, i) => new PlannedEffect(s, steps.Count > 1 ? $"{reason} [{i + 1}/{steps.Count}]" : reason))
            .ToList();
        _dispatcher.EnqueueSequence(planned, user, ct, fromChat, tracker);
    }

    private void LogUnmapped(string name, string id, long diamonds, int repeat)
    {
        var label = string.IsNullOrWhiteSpace(name) ? $"id {id}" : name;
        BridgeLog.Warn($"Sin mapeo: {label} id={(string.IsNullOrWhiteSpace(id) ? "?" : id)} {diamonds}d x{repeat}", Activity.Of(Activity.GiftUnmapped, label));

        var hintKey = $"{id}|{GiftKeyNormalizer.Normalize(name)}";
        if (!_seenUnmapped.TryAdd(hintKey, 0))
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(id))
        {
            Console.WriteLine($"  -> {{ \"gift\": \"{name}\", \"id\": \"{id}\", \"effect\": \"impulse\" }}");
        }
        else
        {
            var key = string.IsNullOrWhiteSpace(name) ? id : name;
            Console.WriteLine($"  -> {{ \"gift\": \"{key}\", \"effect\": \"impulse\" }}");
        }
    }

    private static string ViewerName(UserIdentity? user) =>
        user?.Nickname is { Length: > 0 } nick ? nick :
        user?.UniqueId is { Length: > 0 } uid ? uid : "";

    private static string Viewer(string? user) => string.IsNullOrWhiteSpace(user) ? "" : user.Trim();
}
