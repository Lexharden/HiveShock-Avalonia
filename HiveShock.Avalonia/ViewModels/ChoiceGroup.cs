using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>
/// Una opción de un <see cref="ChoiceGroup"/>: texto, valor guardado y (para colores) la muestra. Texto y consejo
/// son claves de traducción: siguen al idioma sin cambiar la opción elegida.
/// </summary>
public sealed partial class ChoiceOption : ViewModelBase
{
    private readonly ChoiceGroup _owner;

    public ChoiceOption(ChoiceGroup owner, string labelKey, string value, string? tipKey, IBrush? swatch)
    {
        _owner = owner;
        LabelKey = labelKey;
        Value = value;
        TipKey = tipKey;
        Swatch = swatch;
    }

    public string LabelKey { get; }
    public string? TipKey { get; }
    public string Label => Loc.T(LabelKey);
    public string Value { get; }
    public string? Tip => TipKey is null ? null : Loc.T(TipKey);
    public IBrush? Swatch { get; }

    [ObservableProperty] private bool _isSelected;

    [RelayCommand]
    private void Pick() => _owner.Value = Value;
}

/// <summary>
/// Grupo de opciones excluyentes (chips o colores) con su valor elegido. Evita un bool por opción en los ViewModels:
/// la vista enlaza <see cref="Options"/> y el ViewModel lee <see cref="Value"/> y escucha <see cref="Changed"/>.
/// </summary>
public sealed class ChoiceGroup : ObservableObject
{
    private string _value;

    public ChoiceGroup(string initial) => _value = initial;

    public ObservableCollection<ChoiceOption> Options { get; } = [];

    /// <summary>Al elegir otra opción (desde la vista o desde código).</summary>
    public event Action? Changed;

    public string Value
    {
        get => _value;
        set
        {
            value ??= "";
            if (_value == value)
            {
                Sync();
                return;
            }

            _value = value;
            Sync();
            OnPropertyChanged();
            Changed?.Invoke();
        }
    }

    /// <summary>Pone el valor sin avisar (al cargar preferencias).</summary>
    public void Load(string value)
    {
        _value = value ?? "";
        Sync();
        OnPropertyChanged(nameof(Value));
    }

    /// <param name="labelKey">Clave del texto de la opción (p. ej. <c>choice.arriba</c>).</param>
    /// <param name="tipKey">Clave del consejo emergente, si lo hay.</param>
    public ChoiceGroup Add(string labelKey, string value, string? tipKey = null)
    {
        Options.Add(new ChoiceOption(this, labelKey, value, tipKey, null));
        Sync();
        return this;
    }

    public ChoiceGroup AddColor(string labelKey, string hex, string? sample = null)
    {
        Options.Add(new ChoiceOption(this, labelKey, hex, null, Brush.Parse(sample ?? hex)));
        Sync();
        return this;
    }

    private void Sync()
    {
        foreach (var option in Options)
        {
            option.IsSelected = string.Equals(option.Value, _value, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Paleta de acentos común a todos los overlays ("" = el del tema).</summary>
    public static ChoiceGroup Accents(string initial) => new ChoiceGroup(initial)
        .AddColor("color.theme", "", "#EBA00A")
        .AddColor("color.pink", "#FF4F9A")
        .AddColor("color.cyan", "#25D9F5")
        .AddColor("color.lime", "#7BE35A")
        .AddColor("color.purple", "#A46BFF")
        .AddColor("color.red", "#FF5A4F")
        .AddColor("color.white", "#F7F7F7");

    /// <summary>Las transiciones de aparecer/desvanecer, las mismas en todos los overlays.</summary>
    public static ChoiceGroup Transitions(string initial) => new ChoiceGroup(initial)
        .Add("choice.desvanecer", HiveShock.Overlays.GiftBoard.TransitionFade)
        .Add("choice.deslizar", HiveShock.Overlays.GiftBoard.TransitionSlide)
        .Add("choice.zoom", HiveShock.Overlays.GiftBoard.TransitionZoom)
        .Add("choice.girar", HiveShock.Overlays.GiftBoard.TransitionFlip)
        .Add("choice.sin_efecto", HiveShock.Overlays.GiftBoard.TransitionNone);
}
