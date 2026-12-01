using Avalonia.Controls;
using HiveShock.Avalonia.Services;
using HiveShock.Overlays;

namespace HiveShock.Avalonia.Views.Overlays;

/// <summary>
/// Ventana de alertas de Twitch (bits y puntos) para OBS. Tamaño fijo como la de alertas: la alerta se coloca arriba,
/// al centro o abajo dentro de ella. Sin sonido (la página web sí lo tiene).
/// </summary>
public sealed class TwitchAlertOverlayWindow : OverlayWindow
{
    private const double BaseWidth = 760;
    private const double BaseHeight = 340;

    private readonly TwitchAlertView _view = new();
    private int _version;

    public TwitchAlertOverlayWindow() : base("Alertas de Twitch")
    {
        SizeToContent = SizeToContent.Manual;
        Content = _view;
    }

    public void ApplyLook(UiPreferences prefs, double scale)
    {
        var design = prefs.ResolveTwitchAlertDesign();
        var u = Math.Clamp(scale, 1.0, 3.0) / 1.5;
        Width = Math.Max(BaseWidth, design.IconSize * 6) * u;
        Height = Math.Max(BaseHeight, design.IconSize * 2.6 + 150) * u;
        _view.Look = new TwitchAlertLook(design, prefs, scale, ++_version);
    }

    public void Push(TwitchAlertRequest request) => _view.Push(request);
}

/// <summary>Ventana del panel de Twitch (meta de bits, top y canjes); el dibujo es de <see cref="TwitchBoardView"/>.</summary>
public sealed class TwitchBoardOverlayWindow : OverlayWindow
{
    private readonly TwitchBoardView _view = new();
    private UiPreferences _look = new();
    private double _scale = 1.5;
    private TwitchTally _tally = TwitchTally.Empty;
    private IReadOnlyList<TwitchMenuItem> _menu = [];
    private int _version;

    public TwitchBoardOverlayWindow() : base("Panel de Twitch")
    {
        Content = _view;
    }

    public void ApplyLook(UiPreferences prefs, double scale)
    {
        _look = prefs;
        _scale = scale;
        Render();
    }

    public void Apply(TwitchTally tally)
    {
        _tally = tally;
        Render();
    }

    public void ApplyMenu(IReadOnlyList<TwitchMenuItem> menu)
    {
        _menu = menu;
        Render();
    }

    /// <summary>Ilumina la fila de la tabla de efectos que acaba de activar alguien.</summary>
    public void Flash(TwitchMenuHit hit) => _view.Flash(hit);

    private void Render() =>
        _view.Apply(new TwitchBoardPreview(_tally, _look.ResolveTwitchBoardDesign(), _look, _scale, ++_version, _menu));
}
