using HiveShock.Configuration;
using HiveShock.Localization;

namespace HiveShock.Tests.Localization;

/// <summary>
/// Textos de los perfiles (escritos en español): salen en el idioma de la app si son los de fábrica y tal cual si el
/// usuario los cambió o son nombres propios.
/// </summary>
public sealed class GameTextTests
{
    [Fact]
    public void Spanish_shows_the_profile_text_as_written()
    {
        using var isolation = Loc.Instance.Isolate();
        Assert.Equal("Congelar", GameText.Translate("Congelar"));
        Assert.Equal("", GameText.Translate(null));
    }

    [Theory]
    [InlineData("Congelar", "en", "Freeze")]
    [InlineData("Congelar", "pt-BR", "Congelar")]
    [InlineData("Enemigo — Murciélago", "en", "Enemy — Bat")]
    [InlineData("Enemigo elite — Iron Knuckle", "en", "Elite enemy — Iron Knuckle")]
    [InlineData("Teletransporte — Lago Hylia", "en", "Warp — Lake Hylia")]
    [InlineData("Mensaje: Detrás de ti", "pt-BR", "Mensagem: Atrás de você")]
    [InlineData("Corazones", "en", "Hearts")]
    public void Known_texts_and_prefixes_are_translated(string spanish, string language, string expected)
    {
        using var isolation = Loc.Instance.Isolate();
        Loc.Instance.SetLanguage(language);
        Assert.Equal(expected, GameText.Translate(spanish));
    }

    [Fact]
    public void Texts_written_by_the_user_stay_as_they_are()
    {
        using var isolation = Loc.Instance.Isolate();
        Loc.Instance.SetLanguage("en");
        Assert.Equal("Mi efecto favorito", GameText.Translate("Mi efecto favorito"));
        Assert.Equal("Enemigo—sin espacio", GameText.Translate("Enemigo—sin espacio"));
    }

    [Fact]
    public void Effect_catalog_describes_effects_in_the_app_language()
    {
        using var isolation = Loc.Instance.Isolate();
        var labels = new Dictionary<string, string> { ["freeze"] = "Congelar", ["custom"] = "Lo mío" };
        var catalog = new EffectCatalog(
            new Dictionary<string, Dictionary<string, System.Text.Json.JsonElement>>(),
            labels);

        Assert.Equal("Congelar", catalog.Describe("freeze"));
        Loc.Instance.SetLanguage("en");
        Assert.Equal("Freeze", catalog.Describe("freeze"));
        Assert.Equal("Lo mío", catalog.Describe("custom"));
    }

    [Fact]
    public void Every_built_in_profile_text_is_known_or_a_proper_name()
    {
        // Las etiquetas de los perfiles de fábrica que cambian al traducirse deben estar en game.text.*; esta prueba
        // avisa si se añade una etiqueta nueva sin traducción (los nombres propios cortos se aceptan tal cual).
        using var isolation = Loc.Instance.Isolate();
        Loc.Instance.SetLanguage("en");
        var root = FindRepoFile("config/profiles");
        var untranslated = new List<string>();
        foreach (var dir in Directory.GetDirectories(root))
        {
            var info = System.Text.Json.JsonSerializer.Deserialize<GameProfileInfo>(
                File.ReadAllText(Path.Combine(dir, "profile.json")), JsonDefaults.Options)!;
            foreach (var label in info.Labels.Values)
            {
                if (GameText.Translate(label) == label && LooksSpanish(label))
                {
                    untranslated.Add($"{Path.GetFileName(dir)}: {label}");
                }
            }
        }

        Assert.Empty(untranslated);
    }

    private static bool LooksSpanish(string text) =>
        text.IndexOfAny(['á', 'é', 'í', 'ó', 'ú', 'ñ']) >= 0 ||
        text.Split(' ', '(', ')', '—').Any(w => w is "de" or "el" or "la" or "los" or "las" or "con" or "sin" or "a" or "y");

    private static string FindRepoFile(string relative)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException(relative);
    }
}
