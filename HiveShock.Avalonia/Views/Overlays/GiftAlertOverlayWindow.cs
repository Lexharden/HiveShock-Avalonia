using HiveShock.Avalonia.Services;
using HiveShock.Configuration;
using HiveShock.Overlays;

namespace HiveShock.Avalonia.Views.Overlays;

/// <summary>
/// Ventana con el panel de regalos para capturar en OBS. Se ajusta sola al tamaño de la rejilla (filas × columnas),
/// así que basta con colocarla; el dibujo y las animaciones son de <see cref="GiftBoardView"/>.
/// </summary>
public sealed class GiftAlertOverlayWindow : OverlayWindow
{
    private readonly GiftBoardView _board = new();
    private IReadOnlyList<EditableGift> _gifts = [];
    private UiPreferences _look = new();
    private double _scale = 1.5;

    public GiftAlertOverlayWindow() : base("Regalos")
    {
        Content = _board;
        Closed += (_, _) => _board.Stop();
    }

    public void ApplyLook(UiPreferences prefs, double scale, IEnumerable<EditableGift>? gifts = null)
    {
        _look = prefs;
        _scale = scale;
        if (gifts != null)
        {
            _gifts = gifts.ToList();
        }

        Render();
    }

    public void Apply(IEnumerable<EditableGift> gifts)
    {
        _gifts = gifts.ToList();
        Render();
    }

    public void Highlight(string giftName, string? giftId) => _board.Highlight(giftName, giftId);

    private void Render()
    {
        var settings = _look.ResolveGiftBoard();
        _board.Apply(GiftBoard.Arrange(_gifts, settings), settings, _look, _scale);
    }
}
