namespace HiveShock.Hosting;

public sealed class OverlayGiftHitEventArgs : EventArgs
{
    public string GiftName { get; }
    public string GiftId { get; }

    public OverlayGiftHitEventArgs(string giftName, string giftId)
    {
        GiftName = giftName ?? "";
        GiftId = giftId ?? "";
    }
}

/// <summary>Algo que merece una alerta en pantalla (regalo, seguidor…): quién, qué y cuántos.</summary>
public sealed class OverlayAlertEventArgs : EventArgs
{
    public string Kind { get; }
    public string User { get; }
    public string Title { get; }
    public int Count { get; }
    public string GiftId { get; }

    public OverlayAlertEventArgs(string kind, string user, string title, int count = 1, string? giftId = null)
    {
        Kind = kind ?? "";
        User = user ?? "";
        Title = title ?? "";
        Count = Math.Max(1, count);
        GiftId = giftId ?? "";
    }
}

/// <summary>
/// Algo de Twitch con overlay propio: bits (<c>bits</c>, la cantidad son los bits) o un canje de puntos del canal
/// (<c>redeem</c>, la cantidad es el coste y <see cref="Title"/> la recompensa).
/// </summary>
public sealed class OverlayTwitchEventArgs : EventArgs
{
    public string Kind { get; }
    public string User { get; }
    public int Amount { get; }
    public string Title { get; }
    public string Message { get; }

    /// <summary>Lo que lanza en el juego según las reglas de Twitch («Curar»); vacío si no hace nada.</summary>
    public string Effect { get; }

    public OverlayTwitchEventArgs(string kind, string user, int amount, string? title = null, string? message = null, string? effect = null)
    {
        Effect = effect?.Trim() ?? "";
        Kind = kind ?? "";
        User = user ?? "";
        Amount = Math.Max(0, amount);
        Title = title ?? "";
        Message = message ?? "";
    }
}

/// <summary>Aviso al overlay cuando un gift mapeado se dispara (live o Probar).</summary>
public sealed class OverlayNotifier
{
    public event EventHandler<OverlayGiftHitEventArgs>? GiftReceived;

    public event EventHandler<OverlayAlertEventArgs>? AlertRaised;

    public event EventHandler<OverlayTwitchEventArgs>? TwitchRaised;

    public void Notify(string giftName, string? giftId) =>
        GiftReceived?.Invoke(this, new OverlayGiftHitEventArgs(giftName, giftId ?? ""));

    /// <summary>Alerta en pantalla: un regalo («gift»), un seguidor nuevo («follow»), etc.</summary>
    public void Alert(string kind, string user, string title = "", int count = 1, string? giftId = null) =>
        AlertRaised?.Invoke(this, new OverlayAlertEventArgs(kind, user, title, count, giftId));

    /// <summary>Bits o canje de puntos para los overlays de Twitch (alertas y panel).</summary>
    public void Twitch(string kind, string user, int amount, string? title = null, string? message = null, string? effect = null) =>
        TwitchRaised?.Invoke(this, new OverlayTwitchEventArgs(kind, user, amount, title, message, effect));
}
