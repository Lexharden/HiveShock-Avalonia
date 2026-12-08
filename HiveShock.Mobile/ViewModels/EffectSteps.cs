using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Configuration;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels;

/// <summary>Los efectos del juego activo, para los editores de efectos (lo da <see cref="MainViewModel"/>).</summary>
public interface IEffectSource
{
    /// <summary>Los efectos para los desplegables (id y nombre).</summary>
    ObservableCollection<EffectItem> Effects { get; }

    /// <summary>El catálogo del juego, con los parámetros de cada efecto.</summary>
    EffectCatalog Catalog { get; }

    bool EffectExists(string effectId);

    /// <summary>El efecto con el que empieza uno nuevo.</summary>
    string DefaultEffectId();
}

/// <summary>
/// Un parámetro de un efecto (p. ej. «Corazones»). Vacío = el valor por defecto del juego. Escribe directamente en el
/// diccionario del modelo (del efecto principal o de un efecto adicional).
/// </summary>
public sealed partial class EffectParamField : ObservableObject
{
    private readonly IDictionary<string, double> _store;
    private readonly EffectParamDef _def;
    private readonly Action _changed;

    public EffectParamField(IDictionary<string, double> store, EffectParamDef def, Action changed)
    {
        _store = store;
        _def = def;
        _changed = changed;
        if (store.TryGetValue(def.Key, out var wire))
        {
            _valueText = Format(def.ToUi(wire));
        }
    }

    public string Label => _def.Label;

    public string Range => $"{Format(_def.Min)} – {Format(_def.Max)}";

    [ObservableProperty] private string _valueText = "";

    /// <summary>Hay texto y no es un número: se avisa y no se guarda.</summary>
    public bool IsInvalid => ValueText.Trim().Length > 0 && !TryParse(ValueText, out _);

    partial void OnValueTextChanged(string value)
    {
        OnPropertyChanged(nameof(IsInvalid));
        if (string.IsNullOrWhiteSpace(value))
        {
            _store.Remove(_def.Key);
        }
        else if (TryParse(value, out var ui))
        {
            _store[_def.Key] = _def.ToWire(ui);
        }
        else
        {
            return;
        }

        _changed();
    }

    internal static string Format(double value) =>
        Math.Abs(value - Math.Round(value)) < 0.0000001
            ? ((long)Math.Round(value)).ToString(CultureInfo.InvariantCulture)
            : value.ToString("0.##", CultureInfo.InvariantCulture);

    internal static bool TryParse(string text, out double value) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    /// <summary>
    /// Rehace los campos de <paramref name="fields"/> para <paramref name="effectId"/> y quita del modelo los
    /// parámetros que el efecto nuevo no tiene (si no, se mandarían al juego sin sentido).
    /// </summary>
    internal static void Rebuild(
        ObservableCollection<EffectParamField> fields,
        IDictionary<string, double> store,
        EffectCatalog effects,
        string effectId,
        Action changed)
    {
        var schema = effects.GetParamSchema(effectId);
        var allowed = new HashSet<string>(schema.Select(p => p.Key), StringComparer.OrdinalIgnoreCase);
        foreach (var key in store.Keys.Where(k => !allowed.Contains(k)).ToList())
        {
            store.Remove(key);
        }

        fields.Clear();
        foreach (var def in schema)
        {
            fields.Add(new EffectParamField(store, def, changed));
        }
    }
}

/// <summary>Un efecto adicional: cuál, cuánto espera desde el anterior y sus parámetros.</summary>
public sealed partial class EffectStepRow : ObservableObject
{
    private readonly EffectStepList _owner;
    private string _effect;

    internal EffectStepRow(EditableGiftStep model, EffectStepList owner)
    {
        Model = model;
        _owner = owner;
        _effect = model.Effect;
        _delayText = model.DelaySec > 0 ? EffectParamField.Format(model.DelaySec) : "";
        RebuildParams();
    }

    public EditableGiftStep Model { get; }

    public ObservableCollection<EffectItem> EffectChoices => _owner.Choices;

    public ObservableCollection<EffectParamField> ParamFields { get; } = [];

    public bool HasParams => ParamFields.Count > 0;

    /// <summary>Número en la lista (el principal es el 1).</summary>
    [ObservableProperty] private int _number;

    [ObservableProperty] private bool _canMoveUp;
    [ObservableProperty] private bool _canMoveDown;

    /// <summary>El efecto guardado no existe en este juego (se conserva y se avisa).</summary>
    public bool EffectMissing => !string.IsNullOrWhiteSpace(Effect) && !_owner.Exists(Effect);

    /// <summary>El desplegable manda null al rehacer su lista: no es una elección y se ignora.</summary>
    public string Effect
    {
        get => _effect;
        set
        {
            if (value is null)
            {
                OnPropertyChanged();
                return;
            }

            if (SetProperty(ref _effect, value))
            {
                Model.Effect = value;
                RebuildParams();
                OnPropertyChanged(nameof(EffectMissing));
                _owner.NotifyChanged();
            }
        }
    }

    [ObservableProperty] private string _delayText;

    partial void OnDelayTextChanged(string value)
    {
        Model.DelaySec = EffectParamField.TryParse(value, out var seconds)
            ? Math.Clamp(seconds, 0, EffectPlan.MaxDelaySec)
            : 0;
        _owner.NotifyChanged();
    }

    [RelayCommand]
    private void Remove() => _owner.Remove(this);

    [RelayCommand]
    private void MoveUp() => _owner.Move(this, -1);

    [RelayCommand]
    private void MoveDown() => _owner.Move(this, 1);

    internal void RepaintEffect()
    {
        OnPropertyChanged(nameof(Effect));
        OnPropertyChanged(nameof(EffectMissing));
    }

    private void RebuildParams()
    {
        EffectParamField.Rebuild(ParamFields, Model.Params, _owner.Catalog, Effect, _owner.NotifyChanged);
        OnPropertyChanged(nameof(HasParams));
    }
}

/// <summary>
/// «Y después…»: los efectos que se lanzan tras el principal, en orden. Edita en su sitio la lista del modelo
/// (<see cref="EditableGift.MoreSteps"/>, la de una meta, un comando…), así que lo que se ve es lo que se guarda.
/// </summary>
public sealed partial class EffectStepList : ObservableObject
{
    private readonly List<EditableGiftStep> _model;
    private readonly IEffectSource _shell;

    public EffectStepList(List<EditableGiftStep> model, IEffectSource shell)
    {
        _model = model;
        _shell = shell;
        foreach (var step in model)
        {
            Rows.Add(new EffectStepRow(step, this));
        }

        Renumber();
    }

    /// <summary>Algo cambió (efecto, espera, parámetro, orden): para guardar.</summary>
    public event Action? Changed;

    public ObservableCollection<EffectStepRow> Rows { get; } = [];

    internal ObservableCollection<EffectItem> Choices => _shell.Effects;

    internal EffectCatalog Catalog => _shell.Catalog;

    public bool HasSteps => Rows.Count > 0;

    public bool CanAdd => Rows.Count < EffectPlan.MaxSteps - 1;

    public bool AnyMissing => Rows.Any(r => r.EffectMissing);

    /// <summary>Desplegado en la pantalla (en listas y eventos empieza plegado para no ocupar sitio).</summary>
    [ObservableProperty] private bool _isOpen;

    /// <summary>«+ efectos» o «+2 efectos» en el botón que lo despliega.</summary>
    public string Label => Rows.Count == 0 ? Loc.T("mobile.steps.add_more") : Loc.Instance.Plural("steps.summary", Rows.Count);

    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen;

    internal bool Exists(string effectId) => _shell.EffectExists(effectId);

    [RelayCommand]
    private void Add()
    {
        if (!CanAdd)
        {
            return;
        }

        var step = new EditableGiftStep { Effect = _shell.DefaultEffectId() };
        _model.Add(step);
        Rows.Add(new EffectStepRow(step, this));
        Renumber();
        NotifyChanged();
    }

    internal void Remove(EffectStepRow row)
    {
        _model.Remove(row.Model);
        Rows.Remove(row);
        Renumber();
        NotifyChanged();
    }

    internal void Move(EffectStepRow row, int delta)
    {
        var from = Rows.IndexOf(row);
        var to = from + delta;
        if (from < 0 || to < 0 || to >= Rows.Count)
        {
            return;
        }

        Rows.Move(from, to);
        _model.RemoveAt(from);
        _model.Insert(to, row.Model);
        Renumber();
        NotifyChanged();
    }

    /// <summary>La lista de efectos del juego se rehízo (cambio de juego o perfil): repinta los desplegables.</summary>
    public void RepaintEffects()
    {
        foreach (var row in Rows)
        {
            row.RepaintEffect();
        }

        OnPropertyChanged(nameof(AnyMissing));
        OnPropertyChanged(nameof(Label));
    }

    internal void NotifyChanged()
    {
        OnPropertyChanged(nameof(AnyMissing));
        Changed?.Invoke();
    }

    private void Renumber()
    {
        for (var i = 0; i < Rows.Count; i++)
        {
            Rows[i].Number = i + 2;
            Rows[i].CanMoveUp = i > 0;
            Rows[i].CanMoveDown = i < Rows.Count - 1;
        }

        OnPropertyChanged(nameof(HasSteps));
        OnPropertyChanged(nameof(CanAdd));
        OnPropertyChanged(nameof(Label));
    }
}
