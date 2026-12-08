using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace HiveShock.Localization;

/// <summary>
/// Textos de la interfaz en el idioma elegido. Los textos viven en <c>Localization/Strings/&lt;code&gt;.json</c>
/// (incrustados en Core, compartidos por escritorio, móvil y consola), anidados por pantalla y aplanados con puntos:
/// <c>{"studio": {"title": "Inicio"}}</c> → clave <c>studio.title</c>.
/// <para>
/// Nunca lanza por un texto: si falta en el idioma elegido se usa el español, y si tampoco está, la propia clave
/// (que se anota en <see cref="MissingKeys"/>; las pruebas lo impiden antes de publicar). Una traducción con un
/// <c>{0}</c> mal escrito devuelve la plantilla sin formatear en vez de romper la ventana.
/// </para>
/// El log de diagnóstico no pasa por aquí: sigue en español para poder leer cualquier reporte.
/// </summary>
public sealed class Loc
{
    private const string ResourcePrefix = "HiveShock.Localization.";

    private static readonly ConcurrentDictionary<string, FrozenDictionary<string, string>> Tables =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly ConcurrentDictionary<string, byte> _missing = new(StringComparer.Ordinal);
    private readonly object _observersGate = new();
    private readonly List<WeakReference<KeyObservable.Subscription>> _observers = [];
    private volatile State _state;

    /// <summary>Idioma propio de un flujo aislado (ver <see cref="Isolate"/>); null = el de la app.</summary>
    private static readonly AsyncLocal<IsolatedState?> Isolated = new();

    private sealed record State(LanguageInfo Language, FrozenDictionary<string, string> Texts);

    private sealed class IsolatedState(State state)
    {
        public State State { get; set; } = state;
    }

    /// <summary>El estado que ve quien llama: el de su flujo aislado, si lo hay, o el de la app.</summary>
    private State Current => Isolated.Value?.State ?? _state;

    /// <summary>
    /// A partir de aquí, este flujo de ejecución (y lo que lance) tiene su propio idioma, empezando en el
    /// predeterminado: <see cref="SetLanguage"/> solo le afecta a él y el resto de la app no lo nota. Es para las
    /// pruebas, que corren en paralelo y no deben pisarse el idioma. Al desecharlo vuelve al idioma de la app.
    /// </summary>
    public IDisposable Isolate()
    {
        var previous = Isolated.Value;
        Isolated.Value = new IsolatedState(new State(Languages.Default, LoadTable(Languages.DefaultCode)));
        return new IsolationScope(previous);
    }

    private sealed class IsolationScope(IsolatedState? previous) : IDisposable
    {
        public void Dispose() => Isolated.Value = previous;
    }

    public static Loc Instance { get; } = new();

    private Loc()
    {
        // Antes de que SetLanguage la cambie: es la del sistema, para sugerir idioma la primera vez.
        SystemCultureName = CultureInfo.CurrentUICulture.Name;
        _state = new State(Languages.Default, LoadTable(Languages.DefaultCode));
    }

    /// <summary>Cultura de la interfaz del sistema al arrancar (p. ej. «pt-BR»).</summary>
    public string SystemCultureName { get; }

    /// <summary>Idioma en uso.</summary>
    public LanguageInfo Language => Current.Language;

    /// <summary>Cultura del idioma en uso, para fechas y números que se muestran (no para leer ni guardar datos).</summary>
    public CultureInfo Culture => Current.Language.Culture;

    /// <summary>Cambió el idioma (llega en el hilo que llamó a <see cref="SetLanguage"/>).</summary>
    public event EventHandler? LanguageChanged;

    /// <summary>Claves pedidas que no existen ni en español (para diagnóstico y pruebas).</summary>
    public IReadOnlyCollection<string> MissingKeys => [.. _missing.Keys];

    /// <summary>Cambia el idioma; un código desconocido usa el predeterminado. Devuelve el idioma aplicado.</summary>
    public LanguageInfo SetLanguage(string? code)
    {
        var language = Languages.Find(code) ?? Languages.Default;
        if (ReferenceEquals(language, Current.Language))
        {
            return language;
        }

        var state = new State(language, LoadTable(language.Code));
        if (Isolated.Value is { } isolated)
        {
            isolated.State = state;
        }
        else
        {
            _state = state;
            CultureInfo.DefaultThreadCurrentUICulture = language.Culture;
            CultureInfo.CurrentUICulture = language.Culture;
        }

        LanguageChanged?.Invoke(this, EventArgs.Empty);
        NotifyObservers();
        return language;
    }

    /// <summary>Texto de una clave (para XAML: <c>Loc.Instance["clave"]</c>).</summary>
    public string this[string key] => Get(key);

    public string Get(string key)
    {
        var state = Current;
        if (state.Texts.TryGetValue(key, out var text))
        {
            return text;
        }

        if (!ReferenceEquals(state.Language, Languages.Default) &&
            LoadTable(Languages.DefaultCode).TryGetValue(key, out var fallback))
        {
            return fallback;
        }

        _missing.TryAdd(key, 0);
        return key;
    }

    /// <summary>Texto con valores (<c>{0}</c>, <c>{1:N0}</c>…), con el formato de números del idioma elegido.</summary>
    public string Format(string key, params object?[] args)
    {
        var template = Get(key);
        if (args.Length == 0)
        {
            return template;
        }

        try
        {
            return string.Format(Current.Language.Culture, template, args);
        }
        catch (FormatException)
        {
            _missing.TryAdd(key + " (formato)", 0);
            return template;
        }
    }

    /// <summary>
    /// Texto en un idioma concreto, sea cual sea el elegido (p. ej. el registro, que siempre va en español). Si ese
    /// idioma no tiene la clave, se usa la del español.
    /// </summary>
    public string FormatIn(string code, string key, params object?[] args)
    {
        var language = Languages.Find(code) ?? Languages.Default;
        if (!LoadTable(language.Code).TryGetValue(key, out var template) &&
            !LoadTable(Languages.DefaultCode).TryGetValue(key, out template))
        {
            _missing.TryAdd(key, 0);
            return key;
        }

        try
        {
            return args.Length == 0 ? template : string.Format(language.Culture, template, args);
        }
        catch (FormatException)
        {
            _missing.TryAdd(key + " (formato)", 0);
            return template;
        }
    }

    /// <summary>
    /// Singular o plural según <paramref name="count"/>: usa <c>clave.one</c> o <c>clave.other</c>. El número es
    /// <c>{0}</c>; el resto de <paramref name="args"/> va en <c>{1}</c>, <c>{2}</c>…
    /// </summary>
    public string Plural(string key, long count, params object?[] args)
    {
        var form = Current.Language.IsOne(count) ? ".one" : ".other";
        return Format(key + form, [count, .. args]);
    }

    /// <summary>
    /// True si <paramref name="text"/> es el texto de <paramref name="key"/> en algún idioma. Sirve para reconocer un
    /// valor predeterminado que el usuario no tocó (p. ej. el título «Vidas» / «Lives») y cambiarlo con el idioma.
    /// </summary>
    public static bool IsTextOf(string? text, string key)
    {
        var value = text?.Trim();
        return !string.IsNullOrEmpty(value) && Languages.All.Any(l =>
            LoadTable(l.Code).TryGetValue(key, out var candidate) &&
            string.Equals(candidate, value, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Atajo: <c>Loc.T("clave")</c>.</summary>
    public static string T(string key) => Instance.Get(key);

    /// <summary>Atajo: <c>Loc.T("clave", valor)</c>.</summary>
    public static string T(string key, params object?[] args) => Instance.Format(key, args);

    /// <summary>
    /// El texto de una clave ahora y cada vez que cambie el idioma (lo usan los enlaces de la interfaz). Los
    /// suscriptores se guardan con referencia débil: una vista que desaparece no queda retenida por el idioma.
    /// </summary>
    public IObservable<string> Observe(string key) => new KeyObservable(this, key);

    /// <summary>Todas las claves y textos de un idioma, aplanados (sin respaldo). Vacío si no hay archivo.</summary>
    public static FrozenDictionary<string, string> LoadTable(string code) =>
        Tables.GetOrAdd(code, static c => Parse(ReadResource(c)));

    /// <summary>Códigos de los archivos de textos incrustados (para comprobar que coinciden con <see cref="Languages.All"/>).</summary>
    public static IReadOnlyList<string> EmbeddedCodes() =>
    [
        .. typeof(Loc).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Select(n => n[ResourcePrefix.Length..^".json".Length]),
    ];

    private static string? ReadResource(string code)
    {
        using var stream = typeof(Loc).Assembly.GetManifestResourceStream(ResourcePrefix + code + ".json");
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Aplana el JSON anidado. Lanza si el archivo no es un objeto de textos (lo detectan las pruebas).</summary>
    internal static FrozenDictionary<string, string> Parse(string? json)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
        {
            return result.ToFrozenDictionary(StringComparer.Ordinal);
        }

        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        });
        Flatten(doc.RootElement, "", result);
        return result.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static void Flatten(JsonElement element, string prefix, Dictionary<string, string> into)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    Flatten(property.Value, prefix.Length == 0 ? property.Name : prefix + "." + property.Name, into);
                }

                break;
            case JsonValueKind.String:
                if (!into.TryAdd(prefix, element.GetString() ?? ""))
                {
                    throw new InvalidDataException($"Clave de texto repetida: {prefix}");
                }

                break;
            default:
                throw new InvalidDataException($"«{prefix}» debe ser un texto o un grupo de textos.");
        }
    }

    private void NotifyObservers()
    {
        List<KeyObservable.Subscription> alive = [];
        lock (_observersGate)
        {
            _observers.RemoveAll(w =>
            {
                if (w.TryGetTarget(out var s) && !s.IsDisposed)
                {
                    alive.Add(s);
                    return false;
                }

                return true;
            });
        }

        foreach (var subscription in alive)
        {
            subscription.Push();
        }
    }

    private void Register(KeyObservable.Subscription subscription)
    {
        lock (_observersGate)
        {
            _observers.Add(new WeakReference<KeyObservable.Subscription>(subscription));
        }
    }

    private sealed class KeyObservable(Loc owner, string key) : IObservable<string>
    {
        public IDisposable Subscribe(IObserver<string> observer)
        {
            var subscription = new Subscription(owner, key, observer);
            owner.Register(subscription);
            subscription.Push();
            return subscription;
        }

        /// <summary>
        /// La suscripción la retiene quien se suscribió (el enlace de la vista); el idioma solo guarda una referencia
        /// débil a ella.
        /// </summary>
        internal sealed class Subscription(Loc owner, string key, IObserver<string> observer) : IDisposable
        {
            private volatile bool _disposed;

            public bool IsDisposed => _disposed;

            public void Push()
            {
                if (!_disposed)
                {
                    observer.OnNext(owner.Get(key));
                }
            }

            public void Dispose() => _disposed = true;
        }
    }
}
