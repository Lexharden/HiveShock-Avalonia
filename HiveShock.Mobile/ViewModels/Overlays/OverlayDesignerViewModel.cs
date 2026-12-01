using System.Text.Json;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HiveShock.Mobile.ViewModels.Overlays;

/// <summary>
/// Editor de un diseño de overlay: secciones de ajustes, diseños de partida, botones de prueba y restablecer. Cada
/// cambio se aplica al momento (lo ven las fuentes de OBS abiertas) y se guarda poco después.
/// </summary>
public sealed partial class OverlayDesignerViewModel : ObservableObject
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Func<JsonObject> _read;
    private readonly Action<JsonObject> _write;
    private readonly JsonObject _defaults;
    private readonly Action<string> _copy;

    private OverlayDesignerViewModel(
        string title,
        string description,
        Func<string> url,
        IReadOnlyList<DesignSection> sections,
        Func<JsonObject> read,
        Action<JsonObject> write,
        JsonObject defaults,
        Action<string> copy)
    {
        Title = title;
        Description = description;
        _url = url;
        Sections = sections;
        _read = read;
        _write = write;
        _defaults = defaults;
        _copy = copy;
        foreach (var field in Fields)
        {
            field.Changed += OnFieldChanged;
        }

        Load();
    }

    /// <summary>Crea el editor de un diseño de tipo <typeparamref name="T"/> (un record de Core con su <c>Normalized</c>).</summary>
    public static OverlayDesignerViewModel Create<T>(
        string title,
        string description,
        Func<string> url,
        IReadOnlyList<DesignSection> sections,
        Func<T> get,
        Action<T> set,
        T defaults,
        Action<string> copy)
        where T : class
    {
        JsonObject ToJson(T value) => JsonSerializer.SerializeToNode(value, Json) as JsonObject ?? new JsonObject();

        return new OverlayDesignerViewModel(
            title,
            description,
            url,
            sections,
            () => ToJson(get()),
            obj =>
            {
                if (obj.Deserialize<T>(Json) is { } value)
                {
                    set(value);
                }
            },
            ToJson(defaults),
            copy);
    }

    private readonly Func<string> _url;

    public string Title { get; }
    public string Description { get; }
    public IReadOnlyList<DesignSection> Sections { get; }

    public IEnumerable<DesignField> Fields => Sections.SelectMany(s => s.Fields);

    public List<DesignPreset> Presets { get; } = [];
    public List<DesignAction> Actions { get; } = [];

    public bool HasPresets => Presets.Count > 0;
    public bool HasActions => Actions.Count > 0;

    /// <summary>Dirección para OBS (vacía si el servidor está apagado o es el aspecto general).</summary>
    public string Url => _url();

    public bool HasUrl => Url.Length > 0;

    [ObservableProperty] private bool _confirmingReset;

    public OverlayDesignerViewModel WithPreset(string label, JsonObject values)
    {
        Presets.Add(new DesignPreset(label, values));
        return this;
    }

    public OverlayDesignerViewModel WithAction(string label, Action action)
    {
        Actions.Add(new DesignAction(label, new RelayCommand(action)));
        return this;
    }

    /// <summary>Vuelve a leer los valores guardados (al abrir, tras un diseño de partida o al restablecer).</summary>
    public void Load()
    {
        var current = _read();
        foreach (var field in Fields)
        {
            field.Load(current[field.JsonKey]);
        }

        UpdateVisibility();
        OnPropertyChanged(nameof(Url));
        OnPropertyChanged(nameof(HasUrl));
    }

    private void OnFieldChanged(DesignField field)
    {
        var current = _read();
        foreach (var f in Fields)
        {
            current[f.JsonKey] = f.Write();
        }

        _write(current);
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        var toggles = Fields.OfType<ToggleField>().ToDictionary(t => t.Key, t => t.IsOn, StringComparer.Ordinal);
        foreach (var field in Fields)
        {
            field.IsVisible = field.ShowIf is not { } key || !toggles.TryGetValue(key, out var on) || on;
        }
    }

    [RelayCommand]
    private void ApplyPreset(DesignPreset? preset)
    {
        if (preset == null)
        {
            return;
        }

        var current = _read();
        foreach (var (key, value) in preset.Values)
        {
            current[JsonNamingPolicy.CamelCase.ConvertName(key)] = value?.DeepClone();
        }

        _write(current);
        Load();
    }

    /// <summary>Dos toques: el primero pregunta, el segundo deja el diseño de serie.</summary>
    [RelayCommand]
    private void Reset()
    {
        if (!ConfirmingReset)
        {
            ConfirmingReset = true;
            return;
        }

        ConfirmingReset = false;
        _write((JsonObject)_defaults.DeepClone());
        Load();
    }

    [RelayCommand]
    private void CancelReset() => ConfirmingReset = false;

    [RelayCommand]
    private void CopyUrl()
    {
        if (HasUrl)
        {
            _copy(Url);
        }
    }
}
