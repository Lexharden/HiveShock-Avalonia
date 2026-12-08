using System.Globalization;

namespace HiveShock.Localization;

/// <summary>Regla de plural de un idioma: dice si <c>n</c> usa la forma «one» (si no, «other»).</summary>
public delegate bool PluralOneRule(long n);

/// <summary>Un idioma de la interfaz.</summary>
/// <param name="Code">Código BCP 47 (es, en, pt-BR); es también el nombre del archivo de textos.</param>
/// <param name="NativeName">Nombre en su propio idioma, como se muestra en el selector.</param>
/// <param name="IsOne">Cuándo se usa el singular (reglas CLDR simplificadas a one/other).</param>
public sealed record LanguageInfo(string Code, string NativeName, PluralOneRule IsOne)
{
    public CultureInfo Culture { get; } = CultureInfo.GetCultureInfo(Code);
}

/// <summary>
/// Idiomas disponibles. Para añadir uno: su archivo <c>Localization/Strings/&lt;code&gt;.json</c> y una línea aquí.
/// Las pruebas comprueban que cada idioma registrado tenga archivo y todas las claves del español.
/// </summary>
public static class Languages
{
    /// <summary>Idioma predeterminado y de respaldo: todo texto existe en él.</summary>
    public const string DefaultCode = "es";

    public static IReadOnlyList<LanguageInfo> All { get; } =
    [
        new("es", "Español", n => n == 1),
        new("en", "English", n => n == 1),
        // pt-BR (CLDR): 0 y 1 van en singular («0 presente», «1 presente»).
        new("pt-BR", "Português (Brasil)", n => n is 0 or 1),
    ];

    public static LanguageInfo Default => All[0];

    /// <summary>El idioma con ese código exacto (sin distinguir mayúsculas), o null.</summary>
    public static LanguageInfo? Find(string? code) =>
        string.IsNullOrWhiteSpace(code)
            ? null
            : All.FirstOrDefault(l => string.Equals(l.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// El idioma soportado que mejor encaja con una cultura (p. ej. la del sistema): primero el código exacto
    /// (pt-BR), luego el mismo idioma base (pt-PT → pt-BR, en-GB → en, es-MX → es). Si no hay, el predeterminado.
    /// </summary>
    public static LanguageInfo Match(string? cultureName)
    {
        if (Find(cultureName) is { } exact)
        {
            return exact;
        }

        var neutral = (cultureName ?? "").Split('-', '_')[0];
        return All.FirstOrDefault(l =>
                   string.Equals(l.Code.Split('-')[0], neutral, StringComparison.OrdinalIgnoreCase))
               ?? Default;
    }
}
