using Avalonia.Controls;
using Avalonia.Media;

namespace HiveShock.Avalonia.Views.Overlays;

/// <summary>
/// Base de las ventanas para capturar en OBS: sin bordes, transparente, siempre encima, sin robar el foco y
/// arrastrable con el ratón. Por defecto se ajusta al tamaño de su contenido.
/// </summary>
public abstract class OverlayWindow : Window
{
    protected OverlayWindow(string title)
    {
        Title = title + " — HiveShock";
        SetValue(WindowDecorationsProperty, WindowDecorations.None);
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = OperatingSystem.IsWindows();
        ShowActivated = false;
        CanResize = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                BeginMoveDrag(e);
            }
        };
    }
}
