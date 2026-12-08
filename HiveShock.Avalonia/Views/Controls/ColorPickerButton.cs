using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using HiveShock.Avalonia.ViewModels;
using HiveShock.Localization;

namespace HiveShock.Avalonia.Views.Controls;

/// <summary>
/// Muestra «Otro» al lado de una paleta: abre un selector de color (espectro y campo #RRGGBB) para elegir cualquier
/// color además de los de la paleta. Trabaja con un <see cref="ChoiceGroup"/> (<see cref="Group"/>) o con un texto
/// hexadecimal enlazado a dos vías (<see cref="Color"/>; <see cref="Known"/> son los colores de la paleta, separados por comas).
/// </summary>
public sealed class ColorPickerButton : StackPanel
{
    public static readonly StyledProperty<string?> ColorProperty =
        AvaloniaProperty.Register<ColorPickerButton, string?>(nameof(Color), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<ChoiceGroup?> GroupProperty =
        AvaloniaProperty.Register<ColorPickerButton, ChoiceGroup?>(nameof(Group));

    public static readonly StyledProperty<string> KnownProperty =
        AvaloniaProperty.Register<ColorPickerButton, string>(nameof(Known), "");

    /// <summary>Arcoíris: se ve mientras no hay un color propio elegido.</summary>
    private static readonly IBrush Rainbow = new ConicGradientBrush
    {
        GradientStops =
        {
            new GradientStop(Colors.Red, 0), new GradientStop(Colors.Yellow, 1 / 6d), new GradientStop(Colors.Lime, 2 / 6d),
            new GradientStop(Colors.Cyan, 3 / 6d), new GradientStop(Colors.Blue, 4 / 6d), new GradientStop(Colors.Magenta, 5 / 6d),
            new GradientStop(Colors.Red, 1),
        },
    };

    private readonly Button _swatch = new() { Classes = { "swatch" }, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock _label = new() { FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Text = Loc.T("color_picker.custom") };
    private readonly ColorView _picker = new()
    {
        IsAlphaEnabled = false,
        IsAlphaVisible = false,
        IsColorPaletteVisible = false,
        IsColorComponentsVisible = false,
        IsHexInputVisible = false,
        IsAccentColorsVisible = false,
        Width = 300,
        Height = 300,
    };
    private readonly TextBox _hex = new() { Width = 110, MaxLength = 7, PlaceholderText = "#RRGGBB", FontFamily = new FontFamily("Consolas, monospace") };
    private readonly TextBlock _error = new() { FontSize = 11, Text = Loc.T("color_picker.invalid"), IsVisible = false };
    private readonly Flyout _flyout = new() { Placement = PlacementMode.BottomEdgeAlignedLeft };
    private bool _syncing;

    public ColorPickerButton()
    {
        Spacing = 4;
        Children.Add(_swatch);
        Children.Add(_label);
        _label.Bind(TextBlock.ForegroundProperty, _label.GetResourceObservable("MutedBrush"));
        _error.Bind(TextBlock.ForegroundProperty, _error.GetResourceObservable("DangerBrush"));
        ToolTip.SetTip(_swatch, Loc.T("color_picker.tip"));

        var apply = new Button { Content = Loc.T("common.apply"), Classes = { "primary" } };
        apply.Click += (_, _) => Apply();
        var cancel = new Button { Content = Loc.T("common.cancel"), Classes = { "secondary" } };
        cancel.Click += (_, _) => _flyout.Hide();
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new TextBlock { Text = Loc.T("color_picker.code"), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(_hex);
        row.Children.Add(apply);
        row.Children.Add(cancel);
        var body = new StackPanel { Spacing = 10, Margin = new Thickness(4) };
        body.Children.Add(_picker);
        body.Children.Add(row);
        body.Children.Add(_error);
        _flyout.Content = body;
        _swatch.Flyout = _flyout;

        _flyout.Opening += (_, _) => LoadPicker();
        _picker.ColorChanged += (_, e) =>
        {
            if (!_syncing)
            {
                _syncing = true;
                _hex.Text = Hex(e.NewColor);
                _error.IsVisible = false;
                _syncing = false;
            }
        };
        _hex.TextChanged += (_, _) =>
        {
            if (_syncing)
            {
                return;
            }

            var parsed = Normalize(_hex.Text);
            _error.IsVisible = parsed.Length == 0 && !string.IsNullOrWhiteSpace(_hex.Text) && _hex.Text!.Trim().Length >= 6;
            if (parsed.Length > 0)
            {
                _syncing = true;
                _picker.Color = global::Avalonia.Media.Color.Parse(parsed);
                _syncing = false;
            }
        };
        _hex.KeyDown += (_, e) =>
        {
            if (e.Key == global::Avalonia.Input.Key.Enter)
            {
                Apply();
            }
        };
    }

    public string? Color
    {
        get => GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    public ChoiceGroup? Group
    {
        get => GetValue(GroupProperty);
        set => SetValue(GroupProperty, value);
    }

    public string Known
    {
        get => GetValue(KnownProperty);
        set => SetValue(KnownProperty, value);
    }

    private string Current => Group?.Value ?? Color ?? "";

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GroupProperty)
        {
            if (change.OldValue is ChoiceGroup old)
            {
                old.PropertyChanged -= OnGroupChanged;
            }

            if (change.NewValue is ChoiceGroup group)
            {
                group.PropertyChanged += OnGroupChanged;
            }

            Refresh();
        }
        else if (change.Property == ColorProperty || change.Property == KnownProperty)
        {
            Refresh();
        }
    }

    private void OnGroupChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Refresh();

    /// <summary>Un color propio (fuera de la paleta) se pinta en la muestra y se marca como elegido.</summary>
    private void Refresh()
    {
        var hex = Normalize(Current);
        var custom = hex.Length > 0 && !IsKnown(hex);
        _swatch.Background = custom ? new SolidColorBrush(global::Avalonia.Media.Color.Parse(hex)) : Rainbow;
        _swatch.Classes.Set("selected", custom);
        _label.Text = custom ? hex : Loc.T("color_picker.custom");
    }

    private bool IsKnown(string hex)
    {
        if (Group is { } group)
        {
            return group.Options.Any(o => string.Equals(o.Value, hex, StringComparison.OrdinalIgnoreCase));
        }

        return Known.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(k => string.Equals(k, hex, StringComparison.OrdinalIgnoreCase));
    }

    private void LoadPicker()
    {
        var hex = Normalize(Current);
        _syncing = true;
        _picker.Color = hex.Length > 0 ? global::Avalonia.Media.Color.Parse(hex) : global::Avalonia.Media.Color.Parse("#EBA00A");
        _hex.Text = hex.Length > 0 ? hex : Hex(_picker.Color);
        _error.IsVisible = false;
        _syncing = false;
    }

    private void Apply()
    {
        var hex = Normalize(_hex.Text);
        if (hex.Length == 0)
        {
            _error.IsVisible = true;
            return;
        }

        if (Group is { } group)
        {
            group.Value = hex;
        }
        else
        {
            SetCurrentValue(ColorProperty, hex);
        }

        _flyout.Hide();
        Refresh();
    }

    private static string Hex(global::Avalonia.Media.Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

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
