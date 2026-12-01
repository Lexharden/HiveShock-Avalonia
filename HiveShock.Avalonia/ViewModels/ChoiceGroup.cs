using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>Una opción de un <see cref="ChoiceGroup"/>: texto, valor guardado y (para colores) la muestra.</summary>
public sealed partial class ChoiceOption : ObservableObject
{
    private readonly ChoiceGroup _owner;

    public ChoiceOption(ChoiceGroup owner, string label, string value, string? tip, IBrush? swatch)
    {
        _owner = owner;
        Label = label;
        Value = value;
        Tip = tip;
        Swatch = swatch;
    }

    public string Label { get; }
    public string Value { get; }
    public string? Tip { get; }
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

    public ChoiceGroup Add(string label, string value, string? tip = null)
    {
        Options.Add(new ChoiceOption(this, label, value, tip, null));
        Sync();
        return this;
    }

    public ChoiceGroup AddColor(string label, string hex, string? sample = null)
    {
        Options.Add(new ChoiceOption(this, label, hex, null, Brush.Parse(sample ?? hex)));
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
        .AddColor("Tema", "", "#EBA00A")
        .AddColor("Rosa", "#FF4F9A")
        .AddColor("Cian", "#25D9F5")
        .AddColor("Lima", "#7BE35A")
        .AddColor("Morado", "#A46BFF")
        .AddColor("Rojo", "#FF5A4F")
        .AddColor("Blanco", "#F7F7F7");

    /// <summary>Las transiciones de aparecer/desvanecer, las mismas en todos los overlays.</summary>
    public static ChoiceGroup Transitions(string initial) => new ChoiceGroup(initial)
        .Add("Desvanecer", HiveShock.Overlays.GiftBoard.TransitionFade)
        .Add("Deslizar", HiveShock.Overlays.GiftBoard.TransitionSlide)
        .Add("Zoom", HiveShock.Overlays.GiftBoard.TransitionZoom)
        .Add("Girar", HiveShock.Overlays.GiftBoard.TransitionFlip)
        .Add("Sin efecto", HiveShock.Overlays.GiftBoard.TransitionNone);
}
