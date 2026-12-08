using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels.Overlays;

/// <summary>
/// Un ajuste de un diseño de overlay (un interruptor, una lista de opciones, un número, un texto o un color). Lee y
/// escribe su valor en el JSON del diseño (<see cref="JsonKey"/>, la propiedad del record de Core en camelCase): así
/// un mismo editor sirve para los seis overlays sin una pantalla escrita a mano para cada uno.
/// </summary>
public abstract partial class DesignField : ObservableObject
{
    private bool _loading;

    protected DesignField(string key, string label, string hint)
    {
        Key = key;
        JsonKey = JsonNamingPolicy.CamelCase.ConvertName(key);
        Label = label;
        Hint = hint;
    }

    /// <summary>Nombre de la propiedad en el record del diseño (p. ej. <c>DurationSeconds</c>).</summary>
    public string Key { get; }

    public string JsonKey { get; }
    public string Label { get; }
    public string Hint { get; }
    public bool HasHint => Hint.Length > 0;

    /// <summary>Solo se enseña si el interruptor con esta clave está encendido (p. ej. los segundos de la rotación).</summary>
    public string? ShowIf { get; init; }

    [ObservableProperty] private bool _isVisible = true;

    /// <summary>El usuario cambió el valor (no salta al cargarlo).</summary>
    public event Action<DesignField>? Changed;

    public void Load(JsonNode? node)
    {
        _loading = true;
        try
        {
            Read(node);
        }
        finally
        {
            _loading = false;
        }
    }

    protected abstract void Read(JsonNode? node);

    /// <summary>El valor para el JSON del diseño (un nodo nuevo cada vez).</summary>
    public abstract JsonNode? Write();

    protected void Notify()
    {
        if (!_loading)
        {
            Changed?.Invoke(this);
        }
    }

    protected static double ReadDouble(JsonNode? node, double fallback)
    {
        try
        {
            return node is JsonValue v && v.TryGetValue<double>(out var d) ? d : fallback;
        }
        catch (Exception)
        {
            return fallback;
        }
    }

    protected static string ReadString(JsonNode? node)
    {
        try
        {
            return node is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
        }
        catch (Exception)
        {
            return "";
        }
    }
}

/// <summary>Sí/no.</summary>
public sealed partial class ToggleField(string key, string label, string hint = "") : DesignField(key, label, hint)
{
    [ObservableProperty] private bool _isOn;

    partial void OnIsOnChanged(bool value) => Notify();

    protected override void Read(JsonNode? node)
    {
        try
        {
            IsOn = node is JsonValue v && v.TryGetValue<bool>(out var b) && b;
        }
        catch (Exception)
        {
            IsOn = false;
        }
    }

    public override JsonNode? Write() => JsonValue.Create(IsOn);
}

/// <summary>Una opción de una lista, pintada como chip.</summary>
public sealed partial class ChoiceItem : ObservableObject
{
    private readonly Action<ChoiceItem> _picked;

    public ChoiceItem(string label, string value, string group, Action<ChoiceItem> picked)
    {
        Label = label;
        Value = value;
        Group = group;
        _picked = picked;
    }

    public string Label { get; }
    public string Value { get; }

    /// <summary>Grupo de los RadioButton: único por campo para que dos listas no se desmarquen entre sí.</summary>
    public string Group { get; }

    [ObservableProperty] private bool _isSelected;

    partial void OnIsSelectedChanged(bool value)
    {
        if (value)
        {
            _picked(this);
        }
    }
}

/// <summary>Una opción entre varias (estilo, posición, animación…).</summary>
public sealed class ChoiceField : DesignField
{
    private string _value = "";

    public ChoiceField(string key, string label, IEnumerable<(string Label, string Value)> options, string hint = "")
        : base(key, label, hint)
    {
        var group = "f-" + Guid.NewGuid().ToString("N");
        Options = options.Select(o => new ChoiceItem(o.Label, o.Value, group, OnPicked)).ToList();
    }

    public IReadOnlyList<ChoiceItem> Options { get; }

    private void OnPicked(ChoiceItem item)
    {
        if (_value == item.Value)
        {
            return;
        }

        _value = item.Value;
        Notify();
    }

    protected override void Read(JsonNode? node)
    {
        var value = ReadString(node);
        _value = Options.Any(o => o.Value == value) ? value : Options.FirstOrDefault()?.Value ?? "";
        foreach (var option in Options)
        {
            option.IsSelected = option.Value == _value;
        }
    }

    public override JsonNode? Write() => JsonValue.Create(_value);
}

/// <summary>Un número con deslizador (tamaños, segundos, opacidades…).</summary>
public sealed partial class NumberField : DesignField
{
    public NumberField(string key, string label, double min, double max, double step, string hint = "")
        : base(key, label, hint)
    {
        Min = min;
        Max = max;
        Step = step;
    }

    public double Min { get; }
    public double Max { get; }
    public double Step { get; }

    /// <summary>Se guarda como entero (columnas, milisegundos…).</summary>
    public bool Integer { get; init; }

    /// <summary>Se enseña como porcentaje (0,8 → 80 %).</summary>
    public bool Percent { get; init; }

    /// <summary>Unidad tras el número (s, px, ms…).</summary>
    public string Unit { get; init; } = "";

    /// <summary>Texto para el 0 (p. ej. «la general» en la opacidad del fondo).</summary>
    public string? ZeroText { get; init; }

    [ObservableProperty] private double _value;

    public string Display
    {
        get
        {
            if (ZeroText != null && Value <= Min + Step / 2)
            {
                return ZeroText;
            }

            if (Percent)
            {
                return $"{Math.Round(Value * 100):0} %";
            }

            var number = Integer || Step >= 1
                ? Math.Round(Value).ToString("0", CultureInfo.CurrentCulture)
                : Value.ToString("0.##", CultureInfo.CurrentCulture);
            return Unit.Length > 0 ? $"{number} {Unit}" : number;
        }
    }

    partial void OnValueChanged(double value)
    {
        OnPropertyChanged(nameof(Display));
        Notify();
    }

    protected override void Read(JsonNode? node) => Value = Math.Clamp(ReadDouble(node, Min), Min, Max);

    public override JsonNode? Write()
    {
        var snapped = Step > 0 ? Math.Round(Value / Step) * Step : Value;
        if (ZeroText != null && snapped <= Min + Step / 2)
        {
            snapped = 0;
        }

        return Integer ? JsonValue.Create((int)Math.Round(snapped)) : JsonValue.Create(Math.Round(snapped, 3));
    }
}

/// <summary>Un número entero escrito a mano (diamantes, bits, puntos: rangos demasiado grandes para un deslizador).</summary>
public sealed partial class IntField(string key, string label, int min, int max, string hint = "") : DesignField(key, label, hint)
{
    [ObservableProperty] private string _text = "0";

    public bool Invalid => !int.TryParse(Text?.Trim(), out var n) || n < min || n > max;

    partial void OnTextChanged(string value)
    {
        OnPropertyChanged(nameof(Invalid));
        if (!Invalid)
        {
            Notify();
        }
    }

    protected override void Read(JsonNode? node) =>
        Text = ((int)Math.Clamp(ReadDouble(node, min), min, max)).ToString(CultureInfo.InvariantCulture);

    public override JsonNode? Write() =>
        JsonValue.Create(int.TryParse(Text?.Trim(), out var n) ? Math.Clamp(n, min, max) : min);
}

/// <summary>Un texto (títulos y frases de las alertas).</summary>
public sealed partial class TextField(string key, string label, string placeholder = "", string hint = "", int maxLength = 80)
    : DesignField(key, label, hint)
{
    public string Placeholder { get; } = placeholder;
    public int MaxLength { get; } = maxLength;

    [ObservableProperty] private string _text = "";

    partial void OnTextChanged(string value) => Notify();

    protected override void Read(JsonNode? node) => Text = ReadString(node);

    public override JsonNode? Write() => JsonValue.Create(Text ?? "");
}

/// <summary>Una muestra de color para elegir con un toque.</summary>
public sealed record ColorSwatch(string Hex, IBrush Brush);

/// <summary>Un color #RRGGBB; vacío = el de serie.</summary>
public sealed partial class ColorField : DesignField
{
    private static readonly string[] Palette =
    [
        "#EBA00A", "#FFD24A", "#FF5A5F", "#F43021", "#FF4FA3", "#9146FF", "#7C5CFF",
        "#0099FE", "#1DB2A5", "#22C55E", "#F7F7F7", "#9FB0C8", "#24324A", "#0E1520",
    ];

    public ColorField(string key, string label, string? defaultText = null, string hint = "")
        : base(key, label, hint)
    {
        DefaultText = defaultText ?? Loc.T("mobile.ui.default_color");
        Swatches = Palette.Select(hex => new ColorSwatch(hex, new SolidColorBrush(Color.Parse(hex)))).ToList();
    }

    public string DefaultText { get; }
    public IReadOnlyList<ColorSwatch> Swatches { get; }

    [ObservableProperty] private string _text = "";

    public bool HasColor => Normalize(Text).Length > 0;

    public IBrush Preview => HasColor ? new SolidColorBrush(Color.Parse(Normalize(Text))) : Brushes.Transparent;

    public bool Invalid => !string.IsNullOrWhiteSpace(Text) && Normalize(Text).Length == 0;

    /// <summary>Selector de espectro abierto (para cualquier color, además de la paleta y del código #RRGGBB).</summary>
    [ObservableProperty] private bool _pickerOpen;

    private bool _fromPicker;

    /// <summary>El color del selector: sigue al texto y, al moverlo, escribe su código.</summary>
    public Color PickerColor
    {
        get => HasColor ? Color.Parse(Normalize(Text)) : Color.Parse("#EBA00A");
        set
        {
            var hex = $"#{value.R:X2}{value.G:X2}{value.B:X2}";
            if (hex == Normalize(Text))
            {
                return;
            }

            _fromPicker = true;
            Text = hex;
            _fromPicker = false;
        }
    }

    [RelayCommand]
    private void TogglePicker() => PickerOpen = !PickerOpen;

    partial void OnTextChanged(string value)
    {
        OnPropertyChanged(nameof(HasColor));
        OnPropertyChanged(nameof(Preview));
        OnPropertyChanged(nameof(Invalid));
        if (!_fromPicker)
        {
            OnPropertyChanged(nameof(PickerColor));
        }

        if (!Invalid)
        {
            Notify();
        }
    }

    [RelayCommand]
    private void Pick(ColorSwatch? swatch)
    {
        if (swatch != null)
        {
            Text = swatch.Hex;
        }
    }

    [RelayCommand]
    private void Clear() => Text = "";

    protected override void Read(JsonNode? node) => Text = Normalize(ReadString(node));

    public override JsonNode? Write() => JsonValue.Create(Normalize(Text));

    /// <summary>#RRGGBB en mayúsculas (acepta sin # y en minúsculas); "" si no es un color.</summary>
    public static string Normalize(string? value)
    {
        var v = value?.Trim() ?? "";
        if (v.Length == 6)
        {
            v = "#" + v;
        }

        return v.Length == 7 && v[0] == '#' && v.Skip(1).All(Uri.IsHexDigit) ? v.ToUpperInvariant() : "";
    }
}

/// <summary>Un grupo de ajustes con su título (Estilo, Animación, Transparencia…).</summary>
public sealed record DesignSection(string Title, IReadOnlyList<DesignField> Fields);

/// <summary>Un diseño de partida: los valores que cambia (el resto se queda como está).</summary>
public sealed record DesignPreset(string Label, JsonObject Values);

/// <summary>Un botón de prueba del overlay (lanzar una alerta de muestra, resaltar un regalo…).</summary>
public sealed record DesignAction(string Label, IRelayCommand Command);
