using System.Text.Json;
using System.Text.Json.Nodes;
using HiveShock.Configuration;
using HiveShock.Overlays;

namespace HiveShock.Tests.Overlays;

/// <summary>Nombre propio y visibilidad de cada regla de Twitch en la tabla «Bits y efectos».</summary>
public sealed class TwitchMenuNamesTests : IDisposable
{
    private const string GiftsJson = """
        {
          "gifts": [],
          "twitch": {
            "bits": [
              { "min": 100, "effect": "a" },
              { "min": 500, "effect": "b", "overlayName": "  Zombi   sorpresa \n" },
              { "min": 1000, "effect": "c", "overlay": false }
            ],
            "rewards": [
              { "rewardId": "rw-1", "title": "Hidratarse", "effect": "a", "overlayName": "Agua para todos" },
              { "rewardId": "rw-2", "title": "Apagón", "effect": "b", "overlay": false }
            ]
          }
        }
        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "hiveshock-menu-names-" + Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private readonly EffectCatalog _effects;
    private readonly GiftConfigStore _gifts;

    public TwitchMenuNamesTests()
    {
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "gifts.json");
        File.WriteAllText(_path, GiftsJson);
        var map = new Dictionary<string, Dictionary<string, JsonElement>>();
        foreach (var id in new[] { "a", "b", "c" })
        {
            map[id] = JsonDocument.Parse($$"""{ "action": "{{id}}" }""").RootElement
                .EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
        }

        _effects = new EffectCatalog(map);
        _gifts = new GiftConfigStore(_effects);
        _gifts.Reload(_path);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private IReadOnlyList<TwitchMenuItem> Menu() => TwitchEffectMenu.Build(_gifts.Snapshot, _effects);

    [Fact]
    public void The_table_uses_the_chosen_name_or_else_the_effect_name()
    {
        var menu = Menu();

        Assert.Equal(TwitchEffectMenu.Label(EffectPlan.Single("a"), _effects), menu[0].Effect);
        Assert.Equal("Zombi sorpresa", menu[1].Effect);
        Assert.Equal("Agua para todos", menu.Single(m => m.Title == "Hidratarse").Effect);
    }

    [Fact]
    public void Hidden_rules_still_work_but_are_not_drawn()
    {
        var menu = Menu();
        var shown = TwitchEffectMenu.Filtered(menu, TwitchBoardDesign.Default);

        Assert.Equal(5, menu.Count);
        Assert.True(menu.Single(m => m.Amount == 1000).Hidden);
        Assert.True(menu.Single(m => m.Title == "Apagón").Hidden);
        Assert.Equal([100, 500], shown.Where(m => m.Kind == TwitchOverlayKinds.Bits).Select(m => m.Amount));
        Assert.Equal(["Hidratarse"], shown.Where(m => m.Kind == TwitchOverlayKinds.Redeem).Select(m => m.Title));
        // Las reglas siguen funcionando en el juego.
        Assert.Equal(3, _gifts.Snapshot.TwitchBits.Count);
        Assert.NotNull(_gifts.Snapshot.MatchReward("rw-2", "Apagón"));
    }

    [Fact]
    public void A_cheer_that_reaches_a_hidden_bracket_does_not_light_the_one_below()
    {
        var menu = Menu();

        var hit = TwitchEffectMenu.Match(menu, TwitchOverlayKinds.Bits, 1200, null);

        Assert.Equal(1000, hit?.Amount);
        Assert.True(hit!.Hidden);
        Assert.Equal(500, TwitchEffectMenu.Match(menu, TwitchOverlayKinds.Bits, 700, null)?.Amount);
    }

    [Fact]
    public void Names_are_cleaned_and_capped()
    {
        Assert.Equal("", OverlayNames.Clean(null));
        Assert.Equal("", OverlayNames.Clean("   \n "));
        Assert.Equal("Uno dos", OverlayNames.Clean(" Uno \t\n dos "));
        Assert.Equal(OverlayNames.MaxLength, OverlayNames.Clean(new string('x', 100)).Length);
    }

    [Fact]
    public void The_editor_keeps_names_and_visibility_and_writes_only_what_changes()
    {
        var editor = new GiftFileEditor(_path);
        editor.Load();
        Assert.Equal("Zombi sorpresa", editor.TwitchBits[1].OverlayName);
        Assert.False(editor.TwitchBits[2].ShowInOverlay);
        Assert.True(editor.TwitchBits[0].ShowInOverlay);
        Assert.Equal("Agua para todos", editor.TwitchRewards[0].OverlayName);
        Assert.False(editor.TwitchRewards[1].ShowInOverlay);

        editor.TwitchBits[0].OverlayName = "Curita";
        editor.TwitchBits[2].ShowInOverlay = true;
        editor.Save();

        var bits = JsonNode.Parse(File.ReadAllText(_path))!["twitch"]!["bits"]!.AsArray();
        Assert.Equal("Curita", (string?)bits[0]!["overlayName"]);
        Assert.Null(bits[0]!["overlay"]);
        Assert.Null(bits[2]!["overlay"]);
        Assert.Null(bits[2]!["overlayName"]);

        _gifts.Reload(_path);
        var menu = Menu();
        Assert.Equal("Curita", menu[0].Effect);
        Assert.DoesNotContain(menu, m => m.Kind == TwitchOverlayKinds.Bits && m.Hidden);
        Assert.True(menu.Single(m => m.Title == "Apagón").Hidden);
    }
}
