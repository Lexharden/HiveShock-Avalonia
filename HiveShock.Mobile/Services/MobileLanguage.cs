using HiveShock.Localization;

namespace HiveShock.Mobile.Services;

/// <summary>Idioma al arrancar la app móvil (Android e iOS llaman a <see cref="ApplyAtStartup"/> antes de crear la UI).</summary>
public static class MobileLanguage
{
    /// <summary>El usuario aún no eligió idioma: la app enseña la pantalla de elegirlo.</summary>
    public static bool FirstRun { get; private set; }

    /// <summary>
    /// Aplica el idioma guardado. La primera vez propone el del teléfono (si es uno de los disponibles) mientras el
    /// usuario elige. Tiene que ir antes de crear los ViewModels, que arman textos al crearse.
    /// </summary>
    public static void ApplyAtStartup()
    {
        if (LanguageStore.ApplyAtStartup())
        {
            FirstRun = false;
            return;
        }

        Loc.Instance.SetLanguage(LanguageStore.SystemSuggestion().Code);
        FirstRun = true;
    }
}
