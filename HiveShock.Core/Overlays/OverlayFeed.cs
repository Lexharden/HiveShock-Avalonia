using System.Text.Json;
using HiveShock.Configuration;
using HiveShock.Live;

namespace HiveShock.Overlays;

/// <summary>Aspecto de los overlays tal como lo configura el usuario (colores ya resueltos a #RRGGBB / #AARRGGBB).</summary>
public sealed record OverlayLookData(
    double Scale,
    bool ShowBackground,
    double BackgroundOpacity,
    string CardColor,
    string BorderColor,
    string NumberColor,
    string TitleColor,
    string GiftColor,
    string AccentColor,
    string HighlightColor,
    double NumberSize,
    double TitleSize,
    double GiftNameSize,
    bool AlignCenter,
    string GiftsTitle,
    bool ShowGiftsTitle)
{
    /// <summary>Valores razonables para pruebas y para el primer arranque.</summary>
    public static OverlayLookData Default { get; } = new(
        1.5, true, 0.94, "#0E1520", "#24324A", "#F7F7F7", "#9FB0C8", "#F7F7F7", "#EBA00A", "#3A2F0B",
        72, 16, 14, true, "Regalos", true);
}

/// <summary>Un regalo con su nombre y su imagen del catálogo (para las metas y las alertas).</summary>
public sealed record OverlayGiftRef(string Name, string? ImagePath);

/// <summary>
/// Convierte el estado de la app (contador, regalos, metas, aspecto) en los mensajes que leen las páginas de OBS
/// y los publica en el <see cref="WebOverlayServer"/>. No dibuja nada: solo describe qué hay que enseñar.
/// </summary>
public sealed class OverlayFeed
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly WebOverlayServer _server;
    private readonly Func<string, OverlayGiftRef?> _lookup;

    public OverlayFeed(WebOverlayServer server, Func<string, OverlayGiftRef?> lookup)
    {
        _server = server;
        _lookup = lookup;
    }

    public void SetLook(OverlayLookData look) => _server.Publish("look", Serialize(look));

    /// <param name="lives">Modo vidas (el icono automático es un corazón; con muertes, una calavera).</param>
    public void SetCounter(string title, int value, bool lives = false) =>
        _server.Publish("counter", Serialize(new { title, value, lives }));

    public void SetCounterDesign(CounterDesign design) =>
        _server.Publish("counterDesign", Serialize(design.Normalized()));

    public void SetGoalDesign(GoalDesign design) =>
        _server.Publish("goalDesign", Serialize(design.Normalized()));

    public void SetAlertDesign(AlertDesign design) =>
        _server.Publish("alertDesign", Serialize(design.Normalized()));

    public void SetTwitchAlertDesign(TwitchAlertDesign design) =>
        _server.Publish("twitchAlertDesign", Serialize(design.Normalized()));

    public void SetTwitchBoardDesign(TwitchBoardDesign design) =>
        _server.Publish("twitchBoardDesign", Serialize(design.Normalized()));

    /// <summary>Bits de la sesión, top y últimos canjes para el panel de Twitch.</summary>
    public void SetTwitchTally(TwitchTally tally)
    {
        var t = tally.Normalized();
        _server.Publish("twitchTally", Serialize(new
        {
            bitsTotal = t.BitsTotal,
            top = t.Top(10).Select(c => new { user = c.User, bits = c.Bits }),
            redeems = t.Recent(10).Select(r => new { user = r.User, reward = r.Reward, cost = r.Cost, at = r.At.ToUnixTimeMilliseconds() }),
            lastUser = t.LastCheerUser,
            lastBits = t.LastCheerBits,
        }));
    }

    /// <summary>Alerta de Twitch puntual (bits o canje): solo la ven las páginas abiertas en ese momento.</summary>
    /// <param name="effect">Lo que lanza en el juego según las reglas («Curar»); vacío si nada.</param>
    public void TwitchAlert(string kind, string user, int amount, string title, string message, string effect = "") =>
        _server.Push("twitchAlert", Serialize(new { kind, user, amount, title, message, effect }));

    /// <summary>Tabla de efectos del panel de Twitch: qué hace cada tramo de bits y cada recompensa.</summary>
    public void SetTwitchMenu(IReadOnlyList<TwitchMenuItem> items) =>
        _server.Publish("twitchMenu", Serialize(new
        {
            items = items.Select(i => new { kind = i.Kind, amount = i.Amount, title = i.Title, effect = i.Effect }),
        }));

    private IReadOnlyList<EditableGift> _gifts = [];
    private GiftBoardSettings _board = GiftBoardSettings.Default;

    public void SetGifts(IEnumerable<EditableGift> gifts)
    {
        _gifts = gifts.ToList();
        PublishGifts();
    }

    /// <summary>Distribución y animaciones del panel de regalos. Cambia el orden, así que vuelve a mandar la lista.</summary>
    public void SetBoard(GiftBoardSettings settings)
    {
        _board = settings.Normalized();
        _server.Publish("board", Serialize(_board));
        PublishGifts();
    }

    private void PublishGifts()
    {
        var items = GiftBoard.Arrange(_gifts, _board)
            .Select(g => new
            {
                id = g.Id,
                name = g.Name,
                also = g.Also,
                label = g.Label,
                diamonds = g.Diamonds,
                image = _server.RegisterImage(g.ImagePath),
            })
            .ToList();
        _server.Publish("gifts", Serialize(new { items }));
    }

    public void SetGoals(IEnumerable<GoalSnapshot> goals)
    {
        var items = goals.Select(goal => new
        {
            id = goal.Id,
            label = goal.Label,
            count = goal.Count,
            need = goal.Need,
            closed = goal.Closed,
            repeat = goal.Repeat,
            progress = goal.ProgressText,
            gifts = GiftsOf(goal),
        }).ToList();
        _server.Publish("goals", Serialize(new { items }));
    }

    /// <summary>Resalta un regalo en el overlay de regalos (el mismo guiño que hace la ventana nativa).</summary>
    public void Highlight(string giftName, string? giftId) =>
        _server.Push("hit", Serialize(new { name = giftName, id = giftId ?? "" }));

    /// <summary>Alerta puntual: no se guarda, solo la ven las páginas que estén abiertas en ese momento.</summary>
    /// <param name="diamonds">Precio de un regalo, si se conoce (para los filtros y el confeti de regalos grandes).</param>
    public void Alert(string kind, string user, string title, int count, string? imagePath, int? diamonds = null)
    {
        _server.Push("alert", Serialize(new
        {
            kind,
            user,
            title,
            count,
            diamonds,
            image = _server.RegisterImage(imagePath),
        }));
    }

    private List<object> GiftsOf(GoalSnapshot goal)
    {
        var list = new List<object>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in goal.Keys.Where(k => !string.IsNullOrWhiteSpace(k)))
        {
            OverlayGiftRef? info;
            try
            {
                info = _lookup(key);
            }
            catch (Exception)
            {
                info = null;
            }

            // Sin catálogo se enseña al menos el nombre que puso el usuario.
            var shown = info ?? new OverlayGiftRef(key, null);
            if (seen.Add(shown.Name))
            {
                list.Add(new { name = shown.Name, image = _server.RegisterImage(shown.ImagePath) });
            }
        }

        return list;
    }

    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Json);
}
