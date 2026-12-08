using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using HiveShock.Logging;
using HiveShock.Localization;

namespace HiveShock.Live;

public sealed class TwitchEventSubClient
{
    private const string DefaultSocket = "wss://eventsub.wss.twitch.tv/ws";

    public async Task RunAsync(
        string clientId,
        string accessToken,
        string userId,
        Action<ViewerIdentity, string> onChat,
        Action<ViewerIdentity> onFollow,
        Action<ViewerIdentity, int, string> onCheer,
        Action connected,
        CancellationToken ct,
        Func<string, bool>? isNew = null,
        Action<ViewerIdentity, TwitchRedemption>? onRedeem = null)
    {
        var url = DefaultSocket;
        while (!ct.IsCancellationRequested)
        {
            using var socket = new ClientWebSocket();
            socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
            await socket.ConnectAsync(new Uri(url), ct).ConfigureAwait(false);
            url = DefaultSocket;

            string? sessionId = null;
            var keepalive = TimeSpan.FromSeconds(15);

            while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                string? raw;
                try
                {
                    using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    wait.CancelAfter(keepalive);
                    raw = await ReceiveTextAsync(socket, wait.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (OperationCanceledException)
                {
                    BridgeLog.Warn("Twitch: sin keepalive, reconectando.", Activity.Of(Activity.TwitchDropped));
                    break;
                }
                catch (WebSocketException ex)
                {
                    BridgeLog.Warn($"Twitch socket: {ex.Message}", Activity.Of(Activity.TwitchDropped));
                    break;
                }

                if (raw == null)
                {
                    break;
                }
                using var doc = JsonDocument.Parse(raw);
                var root = doc.RootElement;
                var type = root.GetProperty("metadata").GetProperty("message_type").GetString();
                switch (type)
                {
                    case "session_welcome":
                        sessionId = root.GetProperty("payload").GetProperty("session").GetProperty("id").GetString();
                        var timeout = root.GetProperty("payload").GetProperty("session")
                            .TryGetProperty("keepalive_timeout_seconds", out var ks)
                            ? ks.GetInt32()
                            : 10;
                        keepalive = TimeSpan.FromSeconds(Math.Max(10, timeout + 5));
                        await SubscribeAsync(clientId, accessToken, userId, sessionId!, onRedeem != null, ct)
                            .ConfigureAwait(false);
                        connected();
                        break;
                    case "session_keepalive":
                        break;
                    case "session_reconnect":
                        url = root.GetProperty("payload").GetProperty("session").GetProperty("reconnect_url").GetString()
                              ?? DefaultSocket;
                        try
                        {
                            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "reconnect", ct)
                                .ConfigureAwait(false);
                        }
                        catch
                        {
                            // ignore
                        }

                        goto NextSocket;
                    case "notification":
                        HandleNotification(root, onChat, onFollow, onCheer, isNew, onRedeem);
                        break;
                    case "revocation":
                        throw new InvalidOperationException(Loc.T("error.twitch_subscription_revoked"));
                }
            }

            NextSocket:
            if (ct.IsCancellationRequested)
            {
                break;
            }
        }
    }

    /// <summary>
    /// Atiende una notificación de EventSub. Twitch puede repetir una notificación (mismo <c>message_id</c>):
    /// <paramref name="isNew"/> decide si ese id es nuevo; si no lo es, se ignora.
    /// </summary>
    public static void HandleNotification(
        JsonElement root,
        Action<ViewerIdentity, string> onChat,
        Action<ViewerIdentity> onFollow,
        Action<ViewerIdentity, int, string> onCheer,
        Func<string, bool>? isNew = null,
        Action<ViewerIdentity, TwitchRedemption>? onRedeem = null)
    {
        if (isNew != null &&
            root.TryGetProperty("metadata", out var meta) &&
            meta.TryGetProperty("message_id", out var idEl) &&
            idEl.GetString() is { Length: > 0 } messageId &&
            !isNew(messageId))
        {
            return;
        }

        var subType = root.GetProperty("metadata").TryGetProperty("subscription_type", out var st)
            ? st.GetString()
            : "";
        if (!root.TryGetProperty("payload", out var payload) ||
            !payload.TryGetProperty("event", out var evt))
        {
            return;
        }

        if (string.Equals(subType, "channel.chat.message", StringComparison.OrdinalIgnoreCase))
        {
            var viewer = ReadViewer(evt, "chatter_user_id", "chatter_user_login", "chatter_user_name");
            var text = "";
            if (evt.TryGetProperty("message", out var message) &&
                message.TryGetProperty("text", out var t))
            {
                text = t.GetString() ?? "";
            }

            onChat(viewer, text);
            return;
        }

        if (string.Equals(subType, "channel.follow", StringComparison.OrdinalIgnoreCase))
        {
            // Misma clave que usa la recuperación tras un corte: un seguidor no cuenta dos veces.
            if (isNew != null && evt.TryGetProperty("followed_at", out var at) && at.GetString() is { Length: > 0 } followedAt &&
                !isNew(FollowKey(ReadString(evt, "user_id"), followedAt)))
            {
                return;
            }

            onFollow(ReadViewer(evt, "user_id", "user_login", "user_name"));
            return;
        }

        if (string.Equals(subType, TwitchRewardsApi.EventSubType, StringComparison.OrdinalIgnoreCase))
        {
            if (onRedeem == null || TwitchRewardsApi.ParseRedemption(evt) is not { } redemption)
            {
                return;
            }

            // El id del canje es único: aunque Twitch lo mande dos veces con otro message_id, sale una sola vez.
            if (isNew != null && !isNew(RedemptionKey(redemption.Id)))
            {
                return;
            }

            onRedeem(ReadViewer(evt, "user_id", "user_login", "user_name"), redemption);
            return;
        }

        if (string.Equals(subType, "channel.cheer", StringComparison.OrdinalIgnoreCase))
        {
            var bits = 0;
            if (evt.TryGetProperty("bits", out var bitsEl))
            {
                bitsEl.TryGetInt32(out bits);
            }

            if (bits <= 0)
            {
                return;
            }

            var anonymous = evt.TryGetProperty("is_anonymous", out var anon) &&
                            anon.ValueKind == JsonValueKind.True;
            onCheer(
                anonymous
                    ? ViewerIdentity.Twitch(null, null, null)
                    : ReadViewer(evt, "user_id", "user_login", "user_name"),
                bits,
                ReadString(evt, "message"));
        }
    }

    public static string FollowKey(string userId, string followedAt) => $"follow:{userId}:{followedAt}";

    public static string RedemptionKey(string redemptionId) => $"redeem:{redemptionId}";

    private static ViewerIdentity ReadViewer(JsonElement evt, string idProp, string loginProp, string nameProp) =>
        ViewerIdentity.Twitch(ReadString(evt, idProp), ReadString(evt, loginProp), ReadString(evt, nameProp));

    private static string ReadString(JsonElement evt, string prop) =>
        evt.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() ?? "" : "";

    private static async Task SubscribeAsync(
        string clientId,
        string accessToken,
        string userId,
        string sessionId,
        bool redemptions,
        CancellationToken ct)
    {
        await CreateSubscriptionAsync(
            clientId,
            accessToken,
            sessionId,
            "channel.chat.message",
            "1",
            new Dictionary<string, string>
            {
                ["broadcaster_user_id"] = userId,
                ["user_id"] = userId,
            },
            required: true,
            ct).ConfigureAwait(false);

        try
        {
            await CreateSubscriptionAsync(
                clientId,
                accessToken,
                sessionId,
                "channel.follow",
                "2",
                new Dictionary<string, string>
                {
                    ["broadcaster_user_id"] = userId,
                    ["moderator_user_id"] = userId,
                },
                required: false,
                ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            BridgeLog.Warn($"Twitch follow: {ex.Message}", Activity.Of(Activity.TwitchDropped));
        }

        try
        {
            await CreateSubscriptionAsync(
                clientId,
                accessToken,
                sessionId,
                "channel.cheer",
                "1",
                new Dictionary<string, string>
                {
                    ["broadcaster_user_id"] = userId,
                },
                required: false,
                ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            BridgeLog.Warn($"Twitch bits: {ex.Message}", Activity.Of(Activity.TwitchBitsPermission));
        }

        if (!redemptions)
        {
            return;
        }

        // Opcional como los bits: sin puntos de canal (no Afiliado) o sin permiso, el resto sigue funcionando.
        try
        {
            await CreateSubscriptionAsync(
                clientId,
                accessToken,
                sessionId,
                TwitchRewardsApi.EventSubType,
                "1",
                new Dictionary<string, string>
                {
                    ["broadcaster_user_id"] = userId,
                },
                required: false,
                ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            BridgeLog.Warn($"Twitch recompensas: {ex.Message}", Activity.TwitchRewardsProblem(TwitchRewardsIssue.Setup));
        }
    }

    private static async Task CreateSubscriptionAsync(
        string clientId,
        string accessToken,
        string sessionId,
        string type,
        string version,
        Dictionary<string, string> condition,
        bool required,
        CancellationToken ct)
    {
        var http = HiveShock.Net.SharedHttp.Client;
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.twitch.tv/helix/eventsub/subscriptions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.TryAddWithoutValidation("Client-Id", clientId);
        var payload = new Dictionary<string, object?>
        {
            ["type"] = type,
            ["version"] = version,
            ["condition"] = condition,
            ["transport"] = new Dictionary<string, string>
            {
                ["method"] = "websocket",
                ["session_id"] = sessionId,
            },
        };
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        if (response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.Conflict)
        {
            return;
        }

        var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        var message = "Twitch no aceptó la suscripción.";
        try
        {
            using var doc = JsonDocument.Parse(json);
            message = TwitchApi.ReadHelixError(doc.RootElement, message);
        }
        catch
        {
            // keep fallback
        }

        if (required)
        {
            throw new InvalidOperationException(message);
        }

        throw new InvalidOperationException(message);
    }

    private static async Task<string?> ReceiveTextAsync(ClientWebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[16 * 1024];
        using var ms = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, ct).ConfigureAwait(false);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            ms.Write(buffer, 0, result.Count);
            if (result.EndOfMessage)
            {
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}
