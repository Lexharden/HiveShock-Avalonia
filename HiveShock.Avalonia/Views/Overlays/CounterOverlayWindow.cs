using HiveShock.Avalonia.Services;
using HiveShock.Hosting;

namespace HiveShock.Avalonia.Views.Overlays;

/// <summary>Ventana del contador para OBS; el dibujo y las animaciones son de <see cref="CounterView"/>.</summary>
public sealed class CounterOverlayWindow : OverlayWindow
{
    private readonly CounterView _view = new();
    private UiPreferences _look = new();
    private double _scale = 1.5;
    private string _title = "";
    private int _value;
    private bool _lives;
    private int _version;

    public CounterOverlayWindow() : base("Contador")
    {
        Content = _view;
    }

    public void ApplyLook(UiPreferences prefs, double scale)
    {
        _look = prefs;
        _scale = scale;
        Render();
    }

    public void Apply(DeathCounter counter, string? title = null)
    {
        _title = string.IsNullOrWhiteSpace(title) ? counter.Title : title;
        _value = counter.Value;
        _lives = counter.Mode == DeathCounterMode.Lives;
        Render();
    }

    private void Render() =>
        _view.Apply(new CounterPreview(_title, _value, _lives, _look.ResolveCounterDesign(), _look, _scale, ++_version));
}
