using HiveShock.Overlays;

namespace HiveShock.Avalonia.Services;

/// <summary>
/// Lo que pinta la vista previa del panel de regalos. <see cref="Version"/> cambia en cada envío para que el enlace
/// siempre lo note (las preferencias son el mismo objeto aunque hayan cambiado por dentro).
/// </summary>
public sealed record GiftBoardPreview(
    IReadOnlyList<GiftBoardItem> Items,
    GiftBoardSettings Settings,
    UiPreferences Look,
    double Scale,
    int Version);

/// <summary>Petición de resaltar un regalo en la vista previa (el Guid la hace distinta aunque se repita el regalo).</summary>
public sealed record GiftBoardHitRequest(string Name, string Id, Guid Nonce);

/// <summary>Estado del contador para dibujarlo (ventana o vista previa).</summary>
public sealed record CounterPreview(
    string Title,
    int Value,
    bool Lives,
    CounterDesign Design,
    UiPreferences Look,
    double Scale,
    int Version);

/// <summary>Metas, cómo encontrar sus regalos y el diseño con que se pintan.</summary>
public sealed record GoalPreview(
    IReadOnlyList<HiveShock.Live.GoalSnapshot> Goals,
    Func<string, GoalGiftInfo?>? Lookup,
    GoalDesign Design,
    UiPreferences Look,
    double Scale,
    int Version);

/// <summary>Diseño con el que se pintan las alertas.</summary>
public sealed record AlertLook(AlertDesign Design, UiPreferences Look, double Scale, int Version);

/// <summary>Una alerta para enseñar. El Guid la distingue aunque se repita la misma.</summary>
public sealed record AlertRequest(string Kind, string User, string Title, int Count, string? ImagePath, int? Diamonds, Guid Nonce)
{
    public static AlertRequest Create(string kind, string user, string title, int count, string? image, int? diamonds) =>
        new(kind, user, title, Math.Max(1, count), image, diamonds, Guid.NewGuid());
}

/// <summary>Diseño con el que se pintan las alertas de Twitch.</summary>
public sealed record TwitchAlertLook(TwitchAlertDesign Design, UiPreferences Look, double Scale, int Version);

/// <summary>Una alerta de Twitch (bits o canje). El Guid la distingue aunque se repita.</summary>
public sealed record TwitchAlertRequest(string Kind, string User, int Amount, string Title, string Message, string Effect, Guid Nonce)
{
    /// <param name="effect">Lo que lanza en el juego según las reglas de Twitch; vacío si nada.</param>
    public static TwitchAlertRequest Create(
        string kind, string user, int amount, string? title = null, string? message = null, string? effect = null) =>
        new(kind, user, Math.Max(0, amount), title ?? "", message ?? "", effect?.Trim() ?? "", Guid.NewGuid());
}

/// <summary>Lo que pinta el panel de Twitch: bits, top y canjes, con su diseño.</summary>
/// <param name="Menu">Tabla de efectos (qué hace cada tramo de bits y cada recompensa).</param>
public sealed record TwitchBoardPreview(
    TwitchTally Tally,
    TwitchBoardDesign Design,
    UiPreferences Look,
    double Scale,
    int Version,
    IReadOnlyList<TwitchMenuItem>? Menu = null);

/// <summary>Iluminar la fila de la tabla de efectos que acaba de activar alguien.</summary>
public sealed record TwitchMenuHit(string Kind, int Amount, string Title, Guid Nonce);
