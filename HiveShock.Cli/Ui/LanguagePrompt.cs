using HiveShock.Localization;

namespace HiveShock.Ui;

/// <summary>Pregunta el idioma en la consola: cada idioma con su número; Enter = el sugerido por el sistema.</summary>
public static class LanguagePrompt
{
    /// <returns>El idioma elegido, o null si se pulsó Enter o no se entendió la respuesta.</returns>
    public static LanguageInfo? Ask()
    {
        var suggested = LanguageStore.SystemSuggestion();
        Console.WriteLine("  " + Loc.T("cli.language_prompt"));
        for (var i = 0; i < Languages.All.Count; i++)
        {
            var language = Languages.All[i];
            var mark = ReferenceEquals(language, suggested) ? "*" : " ";
            Console.WriteLine($"  [{i + 1}]{mark} {language.NativeName}");
        }

        Console.WriteLine("  " + Loc.T("cli.language_default", suggested.NativeName));
        Console.Write("> ");
        var raw = (Console.ReadLine() ?? "").Trim();
        if (raw.Length == 0)
        {
            return null;
        }

        return int.TryParse(raw, out var n) && n >= 1 && n <= Languages.All.Count
            ? Languages.All[n - 1]
            : Languages.Find(raw);
    }
}
