using CommunityToolkit.Mvvm.ComponentModel;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

/// <summary>Una recompensa de puntos del canal de Twitch y qué hace en el juego.</summary>
public sealed partial class RewardRowViewModel : ViewModelBase
{
    private string _effect = "";
    private string _rewardId = "";

    /// <summary>
    /// Id de la recompensa en Twitch (vacío si se escribió solo el nombre a mano). El desplegable manda null al
    /// quedarse sin opciones (recargar la lista del canal): eso no es una elección del usuario y se ignora.
    /// </summary>
    public string RewardId
    {
        get => _rewardId;
        set
        {
            if (value is null)
            {
                OnPropertyChanged();
                return;
            }

            if (SetProperty(ref _rewardId, value))
            {
                OnPropertyChanged(nameof(IsManual));
            }
        }
    }

    /// <summary>Nombre de la recompensa: lo que se ve en la lista y lo que se usa si el id no coincide.</summary>
    [ObservableProperty] private string _title = "";

    /// <summary>Nombre en los overlays de Twitch (tabla «Bits y efectos» y alertas). Vacío = el del efecto.</summary>
    [ObservableProperty] private string _overlayName = "";

    /// <summary>Sale en la tabla «Bits y efectos» del panel de Twitch.</summary>
    [ObservableProperty] private bool _showInOverlay = true;

    public bool HasOverlayName => !string.IsNullOrWhiteSpace(OverlayName);

    /// <summary>«“Zombi”» en la lista, para ver de un vistazo el nombre propio.</summary>
    public string OverlayNameText => HasOverlayName ? $"“{OverlayName.Trim()}”" : "";

    partial void OnOverlayNameChanged(string value)
    {
        OnPropertyChanged(nameof(HasOverlayName));
        OnPropertyChanged(nameof(OverlayNameText));
    }

    /// <summary>Coste en puntos según la última lista del canal (0 = desconocido). Solo informativo.</summary>
    [ObservableProperty] private int _cost;

    /// <summary>
    /// La creó HiveShock (según la última lista del canal): devuelve puntos y se pausa sola. No se guarda en
    /// gifts.json: lo decide Twitch.
    /// </summary>
    [ObservableProperty] private bool _isManaged;

    /// <summary>Se conoce de qué recompensa se trata y no es de HiveShock (es del panel de Twitch).</summary>
    [ObservableProperty] private bool _isPanelReward;

    public string Effect
    {
        get => _effect;
        set => SetEffectId(ref _effect, value);
    }

    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? Loc.T("reward.unnamed") : Title.Trim();

    /// <summary>« · 500 puntos» detrás del nombre en la lista; vacío si no se conoce el coste.</summary>
    public string CostText => Cost > 0 ? " · " + Loc.T("reward.points", Cost) : "";

    /// <summary>Sin id solo se puede reconocer por el nombre: se muestra el campo para escribirlo.</summary>
    public bool IsManual => string.IsNullOrWhiteSpace(RewardId);

    /// <summary>Efectos que se lanzan después del principal.</summary>
    public StepListViewModel Steps { get; private set; } = null!;

    public string StepSummary => Steps?.Summary ?? "";

    public bool HasExtraSteps => Steps is { HasSteps: true };

    public void AttachSteps(StepListViewModel steps)
    {
        Steps = steps;
        steps.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(StepSummary));
            OnPropertyChanged(nameof(HasExtraSteps));
        };
        OnPropertyChanged(nameof(Steps));
    }

    partial void OnTitleChanged(string value) => OnPropertyChanged(nameof(DisplayTitle));

    /// <summary>Tras rehacer la lista del desplegable, que vuelva a mostrar la recompensa elegida.</summary>
    public void RepaintSelection() => OnPropertyChanged(nameof(RewardId));

    partial void OnCostChanged(int value) => OnPropertyChanged(nameof(CostText));
}

/// <summary>Una recompensa del canal en el desplegable.</summary>
public sealed record RewardChoice(string Id, string Title, int Cost, bool IsActive, bool IsManageable = false)
{
    // Las de HiveShock se pausan solas sin directo: «pausada» no es un aviso para ellas.
    public string Display =>
        $"{Title} · {Loc.T("reward.points", Cost)}{(IsManageable ? " · HiveShock" : IsActive ? "" : " " + Loc.T("reward.inactive"))}";
}
