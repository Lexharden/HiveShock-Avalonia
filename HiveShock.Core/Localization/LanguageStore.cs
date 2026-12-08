using System.Globalization;
using HiveShock.Configuration;

namespace HiveShock.Localization;

/// <summary>
/// El idioma elegido por el usuario, común a escritorio, móvil y consola (<c>language.json</c> en la carpeta de datos,
/// con la misma copia doble y guardado atómico que el resto de preferencias).
/// </summary>
public static class LanguageStore
{
    private const string FileName = "language.json";

    /// <summary>Variable de entorno que fuerza un idioma (pruebas, capturas, consola).</summary>
    public const string OverrideVariable = "HIVESHOCK_LANG";

    public sealed class LanguageSettings
    {
        public string Language { get; set; } = "";
    }

    /// <summary>El idioma guardado, o null si el usuario aún no eligió (primera vez).</summary>
    public static LanguageInfo? LoadSaved() =>
        Languages.Find(UserDataStore.Load<LanguageSettings>(FileName)?.Language);

    public static void Save(LanguageInfo language) =>
        UserDataStore.Save(FileName, new LanguageSettings { Language = language.Code });

    /// <summary>El idioma soportado más parecido al del sistema (español si no hay ninguno).</summary>
    public static LanguageInfo SystemSuggestion() => Languages.Match(Loc.Instance.SystemCultureName);

    /// <summary>
    /// Aplica al arrancar el idioma que toca: el forzado por <see cref="OverrideVariable"/>, el guardado o, la primera
    /// vez, el predeterminado (español) hasta que el usuario elija. Devuelve true si ya había uno elegido.
    /// </summary>
    public static bool ApplyAtStartup()
    {
        if (Languages.Find(Environment.GetEnvironmentVariable(OverrideVariable)) is { } forced)
        {
            Loc.Instance.SetLanguage(forced.Code);
            return true;
        }

        var saved = LoadSaved();
        Loc.Instance.SetLanguage((saved ?? Languages.Default).Code);
        return saved != null;
    }

    /// <summary>Cambia el idioma al momento y lo recuerda.</summary>
    public static void Choose(LanguageInfo language)
    {
        Loc.Instance.SetLanguage(language.Code);
        Save(language);
    }
}
