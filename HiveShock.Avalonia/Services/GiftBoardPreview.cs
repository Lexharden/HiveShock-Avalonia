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
