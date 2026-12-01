using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Overlays;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>
/// Opacidad de un overlay, igual en todos los diseñadores: la del overlay entero y, si se quiere, una propia para el
/// fondo (si no, manda la general de Overlays → General). Avisa con <see cref="Changed"/> para guardar.
/// </summary>
public sealed partial class OpacitySettings : ObservableObject
{
    private bool _loading;

    /// <summary>Opacidad del overlay entero (0.1–1).</summary>
    [ObservableProperty] private double _opacity = 1;

    /// <summary>El fondo usa su propia opacidad en vez de la general.</summary>
    [ObservableProperty] private bool _ownBackground;

    /// <summary>Opacidad propia del fondo (0.05–1), solo si <see cref="OwnBackground"/>.</summary>
    [ObservableProperty] private double _backgroundOpacity = 0.94;

    public event Action? Changed;

    /// <summary>Lo que se guarda en el diseño: 0 = usar la general.</summary>
    public double BackgroundValue => OwnBackground ? Math.Clamp(BackgroundOpacity, OverlayOpacity.MinBackground, 1) : 0;

    public double OpacityValue => Math.Clamp(Opacity, OverlayOpacity.Min, 1);

    /// <summary>Pone los valores guardados sin avisar. <paramref name="general"/> es el punto de partida del fondo propio.</summary>
    public void Load(double opacity, double background, double general)
    {
        _loading = true;
        Opacity = opacity;
        OwnBackground = background > 0;
        BackgroundOpacity = background > 0 ? background : general;
        _loading = false;
    }

    partial void OnOpacityChanged(double value) => Raise();
    partial void OnOwnBackgroundChanged(bool value) => Raise();
    partial void OnBackgroundOpacityChanged(double value) => Raise();

    private void Raise()
    {
        if (!_loading)
        {
            Changed?.Invoke();
        }
    }

    /// <summary>Atajos de opacidad del overlay: «1», «0.85», «0.7», «0.5».</summary>
    [RelayCommand]
    private void Preset(string? value)
    {
        if (double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v))
        {
            Opacity = Math.Clamp(v, OverlayOpacity.Min, 1);
        }
    }
}
