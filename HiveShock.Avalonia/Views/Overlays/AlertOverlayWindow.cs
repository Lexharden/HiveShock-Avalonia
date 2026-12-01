using Avalonia.Controls;
using HiveShock.Avalonia.Services;

namespace HiveShock.Avalonia.Views.Overlays;

/// <summary>
/// Ventana de alertas para OBS. Tamaño fijo (las alertas van y vienen y la captura no debe moverse): la alerta se
/// coloca arriba, al centro o abajo dentro de ella. La ventana nativa no tiene sonido; la página web sí.
/// </summary>
public sealed class AlertOverlayWindow : OverlayWindow
{
    private const double BaseWidth = 760;
    private const double BaseHeight = 320;

    private readonly AlertView _view = new();
    private int _version;

    public AlertOverlayWindow() : base("Alertas")
    {
        SizeToContent = SizeToContent.Manual;
        Content = _view;
    }

    public void ApplyLook(UiPreferences prefs, double scale)
    {
        var design = prefs.ResolveAlertDesign();
        var u = Math.Clamp(scale, 1.0, 3.0) / 1.5;
        Width = Math.Max(BaseWidth, design.ImageSize * 6) * u;
        Height = Math.Max(BaseHeight, design.ImageSize * 2.6 + 120) * u;
        _view.Look = new AlertLook(design, prefs, scale, ++_version);
    }

    public void Push(AlertRequest request) => _view.Push(request);
}
