namespace HiveShock.Localization;

/// <summary>
/// Un texto que se traduce cuando se muestra, no cuando se crea: lo que se guarda en memoria (p. ej. la actividad
/// reciente de Moderación) sale en el idioma nuevo si el usuario lo cambia. <see cref="Spanish"/> es la versión del
/// registro, que siempre va en español.
/// </summary>
public sealed class LocText
{
    private readonly string? _key;
    private readonly string _plain;
    private readonly object?[] _args;

    private LocText(string? key, string plain, object?[] args)
    {
        _key = key;
        _plain = plain;
        _args = args;
    }

    /// <summary>Texto de una clave con sus valores (<c>{0}</c>, <c>{1}</c>…).</summary>
    public static LocText Of(string key, params object?[] args) => new(key, "", args);

    /// <summary>Texto que no se traduce (un nombre, un comando…).</summary>
    public static LocText Plain(string text) => new(null, text, []);

    public static implicit operator LocText(string text) => Plain(text);

    /// <summary>En el idioma elegido.</summary>
    public override string ToString() => _key is null ? _plain : Loc.T(_key, _args);

    /// <summary>En español, para el registro.</summary>
    public string Spanish => _key is null ? _plain : Loc.Instance.FormatIn(Languages.DefaultCode, _key, _args);
}
