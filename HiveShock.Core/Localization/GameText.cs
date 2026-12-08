using System.Collections.Frozen;

namespace HiveShock.Localization;

/// <summary>
/// Textos de los perfiles de juego (nombres de efectos, de parámetros, descripción y ayuda), que se escriben en
/// español en <c>profile.json</c> y <c>effects.json</c>. Se traducen por su texto: si coincide con uno conocido
/// (<c>game.text.*</c>) sale en el idioma de la app; si empieza por un prefijo conocido (<c>game.prefix.*</c>, p. ej.
/// «Enemigo — »), se traduce el prefijo y el resto si también se conoce (los nombres propios quedan igual). Lo que el
/// usuario escribió a su manera, o un perfil propio con textos nuevos, se enseña tal cual.
/// </summary>
public static class GameText
{
    private const string TextGroup = "game.text.";
    private const string PrefixGroup = "game.prefix.";

    private static readonly Lazy<Index> Spanish = new(BuildIndex);

    /// <summary>El texto en el idioma de la app (o tal cual, si no se conoce o la app está en español).</summary>
    public static string Translate(string? text)
    {
        if (string.IsNullOrEmpty(text) || Loc.Instance.Language.Code == Languages.DefaultCode)
        {
            return text ?? "";
        }

        var index = Spanish.Value;
        if (index.Exact.TryGetValue(text, out var key))
        {
            return Loc.T(key);
        }

        foreach (var (spanish, prefixKey) in index.Prefixes)
        {
            if (text.Length > spanish.Length + 1 && text.StartsWith(spanish, StringComparison.Ordinal) &&
                text[spanish.Length] == ' ')
            {
                var rest = text[(spanish.Length + 1)..];
                return Loc.T(prefixKey) + " " + (index.Exact.TryGetValue(rest, out var restKey) ? Loc.T(restKey) : rest);
            }
        }

        return text;
    }

    private static Index BuildIndex()
    {
        var table = Loc.LoadTable(Languages.DefaultCode);
        var exact = new Dictionary<string, string>(StringComparer.Ordinal);
        var prefixes = new List<(string Spanish, string Key)>();
        foreach (var (key, value) in table)
        {
            if (key.StartsWith(TextGroup, StringComparison.Ordinal))
            {
                exact.TryAdd(value, key);
            }
            else if (key.StartsWith(PrefixGroup, StringComparison.Ordinal))
            {
                prefixes.Add((value, key));
            }
        }

        // El más largo primero: «Enemigo elite —» antes que «Enemigo —».
        prefixes.Sort((a, b) => b.Spanish.Length.CompareTo(a.Spanish.Length));
        return new Index(exact.ToFrozenDictionary(StringComparer.Ordinal), prefixes);
    }

    private sealed record Index(FrozenDictionary<string, string> Exact, List<(string Spanish, string Key)> Prefixes);
}
