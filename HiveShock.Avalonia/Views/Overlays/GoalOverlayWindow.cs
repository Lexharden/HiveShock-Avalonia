using HiveShock.Avalonia.Services;
using HiveShock.Live;

namespace HiveShock.Avalonia.Views.Overlays;

/// <summary>Ventana de metas para OBS; el dibujo, la rotación y la celebración son de <see cref="GoalBoardView"/>.</summary>
public sealed class GoalOverlayWindow : OverlayWindow
{
    private readonly GoalBoardView _view = new();
    private UiPreferences _look = new();
    private double _scale = 1.5;
    private IReadOnlyList<GoalSnapshot> _goals = [];
    private int _version;

    /// <summary>Busca el regalo (nombre e imagen) de una clave de meta; sin él solo se muestra el texto de la meta.</summary>
    public Func<string, GoalGiftInfo?>? GiftLookup { get; set; }

    public GoalOverlayWindow() : base("Metas")
    {
        Content = _view;
    }

    public void ApplyLook(UiPreferences prefs, double scale)
    {
        _look = prefs;
        _scale = scale;
        Render();
    }

    public void Apply(IEnumerable<GoalSnapshot> goals)
    {
        _goals = goals.ToList();
        Render();
    }

    private void Render() =>
        _view.Apply(new GoalPreview(_goals, GiftLookup, _look.ResolveGoalDesign(), _look, _scale, ++_version));
}
