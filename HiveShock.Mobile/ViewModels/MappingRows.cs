using CommunityToolkit.Mvvm.ComponentModel;
using HiveShock.Configuration;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels;

public sealed partial class GiftMapRow : ObservableObject
{
    public GiftMapRow(EditableGift model)
    {
        Model = model;
        _name = model.Gift;
        _id = model.Id;
        _effect = model.Effect;
        _note = model.What;
        _minCount = Math.Max(1, model.MinCount);
        _minCountText = _minCount.ToString();
        _each = model.Each;
        _also = string.Join(", ", model.Also);
        _diamonds = model.Diamonds;
        _overlay = model.Overlay;
        _overlayText = model.OverlayText ?? "";
    }

    public EditableGift Model { get; }

    /// <summary>El desplegable manda null al rehacer su lista: no es una elección y se ignora (si no, se perdería el efecto).</summary>
    public string Effect
    {
        get => _effect;
        set
        {
            if (value is null)
            {
                OnPropertyChanged();
                return;
            }

            if (SetProperty(ref _effect, value))
            {
                OnEffectChanged(value);
            }
        }
    }


    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _id = "";
    private string _effect = "";
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private int _minCount = 1;
    [ObservableProperty] private string _minCountText = "1";
    [ObservableProperty] private bool _each;
    [ObservableProperty] private string _also = "";
    [ObservableProperty] private int? _diamonds;

    /// <summary>Sale en el overlay «Panel de regalos».</summary>
    [ObservableProperty] private bool _overlay;

    /// <summary>Texto en el panel; vacío = el nombre del regalo.</summary>
    [ObservableProperty] private string _overlayText = "";

    /// <summary>Texto del efecto para la lista (lo rellena el ViewModel, que conoce los efectos del juego).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MissingEffectWarning))]
    private string _effectText = "";

    /// <summary>El efecto elegido no existe en el juego activo: se avisa en vez de cambiarlo a escondidas.</summary>
    [ObservableProperty] private bool _effectMissing;

    /// <summary>Cambió el idioma: los textos calculados se vuelven a pedir.</summary>
    public void Relocalize() => OnPropertyChanged(string.Empty);

    /// <summary>«12 diamantes» bajo el nombre del regalo (vacío si no se sabe el precio).</summary>
    public string DiamondsText => Diamonds is { } d ? Loc.Instance.Plural("mobile.ui.diamonds", d) : "";

    /// <summary>Aviso del editor cuando el efecto guardado no existe en el juego activo.</summary>
    public string MissingEffectWarning => Loc.T("mobile.ui.saved_effect_missing", EffectText);

    private Avalonia.Media.Imaging.Bitmap? _image;
    private bool _imageLoaded;

    /// <summary>Miniatura del regalo (si está en gifts-images); se carga la primera vez que se pinta.</summary>
    public Avalonia.Media.Imaging.Bitmap? Image
    {
        get
        {
            if (!_imageLoaded)
            {
                _imageLoaded = true;
                _image = HiveShock.Mobile.Services.GiftImageCache.For(Id, Name, Model.Also);
            }

            return _image;
        }
    }

    public bool HasImage => Image != null;

    public string Summary
    {
        get
        {
            var parts = new List<string>();
            if (MinCount > 1)
            {
                parts.Add(Loc.T("mobile.ui.from_count", MinCount));
            }

            if (Each)
            {
                parts.Add(Loc.T("mobile.ui.uno_por_unidad"));
            }

            if (Model.MoreSteps.Count > 0)
            {
                parts.Add(HiveShock.Localization.Loc.Instance.Plural("steps.summary", Model.MoreSteps.Count));
            }

            if (Diamonds is > 0)
            {
                parts.Add($"{Diamonds} 💎");
            }

            return string.Join(" · ", parts);
        }
    }

    /// <summary>Cambió algo que sale en <see cref="Summary"/> sin pasar por una propiedad (los efectos adicionales).</summary>
    public void RefreshSummary() => OnPropertyChanged(nameof(Summary));

    partial void OnNameChanged(string value)
    {
        Model.Gift = value;
        ResetImage();
    }

    partial void OnIdChanged(string value)
    {
        Model.Id = value;
        ResetImage();
    }

    private void OnEffectChanged(string value) => Model.Effect = value;

    partial void OnNoteChanged(string value) => Model.What = value;

    partial void OnMinCountChanged(int value)
    {
        Model.MinCount = Math.Max(1, value);
        OnPropertyChanged(nameof(Summary));
    }

    /// <summary>El campo acepta cualquier texto; solo un número de 1 en adelante cambia el mínimo.</summary>
    partial void OnMinCountTextChanged(string value)
    {
        if (int.TryParse(value?.Trim(), out var n) && n >= 1)
        {
            MinCount = n;
        }

        OnPropertyChanged(nameof(MinCountInvalid));
    }

    public bool MinCountInvalid => !int.TryParse(MinCountText?.Trim(), out var n) || n < 1;

    partial void OnEachChanged(bool value)
    {
        Model.Each = value;
        OnPropertyChanged(nameof(Summary));
    }

    partial void OnDiamondsChanged(int? value)
    {
        Model.Diamonds = value;
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(DiamondsText));
    }

    partial void OnOverlayChanged(bool value) => Model.Overlay = value;

    partial void OnOverlayTextChanged(string value) => Model.OverlayText = value?.Trim() ?? "";

    partial void OnAlsoChanged(string value) =>
        Model.Also = value
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

    private void ResetImage()
    {
        _imageLoaded = false;
        OnPropertyChanged(nameof(Image));
        OnPropertyChanged(nameof(HasImage));
    }
}

public sealed partial class ChatMapRow : MoreStepsRow
{
    [ObservableProperty] private string _word = "";
    private string _effect = "";

    /// <summary>El desplegable manda null al rehacer su lista: no es una elección y se ignora (si no, se perdería el efecto).</summary>
    public string Effect
    {
        get => _effect;
        set
        {
            if (value is null)
            {
                OnPropertyChanged();
                return;
            }

            SetProperty(ref _effect, value);
        }
    }


}

public sealed partial class BitsMapRow : MoreStepsRow
{
    [ObservableProperty] private string _minText = "1";

    /// <summary>Nombre en los overlays de Twitch (tabla «Bits y efectos» y alertas). Vacío = el del efecto.</summary>
    [ObservableProperty] private string _overlayName = "";

    /// <summary>Sale en la tabla «Bits y efectos» del panel de Twitch.</summary>
    [ObservableProperty] private bool _showInOverlay = true;
    private string _effect = "";

    /// <summary>El desplegable manda null al rehacer su lista: no es una elección y se ignora (si no, se perdería el efecto).</summary>
    public string Effect
    {
        get => _effect;
        set
        {
            if (value is null)
            {
                OnPropertyChanged();
                return;
            }

            SetProperty(ref _effect, value);
        }
    }


}

/// <summary>Recompensa de puntos del canal de Twitch → efecto.</summary>
public sealed partial class RewardMapRow : MoreStepsRow
{
    private string _rewardId = "";

    /// <summary>Nombre en los overlays de Twitch (tabla «Bits y efectos» y alertas). Vacío = el del efecto.</summary>
    [ObservableProperty] private string _overlayName = "";

    /// <summary>Sale en la tabla «Bits y efectos» del panel de Twitch.</summary>
    [ObservableProperty] private bool _showInOverlay = true;

    [ObservableProperty] private string _title = "";
    private string _effect = "";

    /// <summary>El desplegable manda null al rehacer su lista: no es una elección y se ignora (si no, se perdería el efecto).</summary>
    public string Effect
    {
        get => _effect;
        set
        {
            if (value is null)
            {
                OnPropertyChanged();
                return;
            }

            SetProperty(ref _effect, value);
        }
    }


    /// <summary>El desplegable manda null al rehacer su lista: no es una elección y se ignora.</summary>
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

            SetProperty(ref _rewardId, value);
        }
    }


    public void RepaintSelection() => OnPropertyChanged(nameof(RewardId));
}

/// <summary>Una recompensa del canal en el desplegable.</summary>
public sealed record RewardOption(string Id, string Title, int Cost, bool IsManageable = false)
{
    /// <summary>«· HiveShock»: creada desde el escritorio, devuelve los puntos y se pausa sola.</summary>
    public string Display => Loc.T("mobile.ui.reward_display", Title, Cost) + (IsManageable ? " · HiveShock" : "");
}

public sealed partial class GoalMapRow : ObservableObject
{
    [ObservableProperty] private string _goalId = "";
    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _needText = "2";
    private string _effect = "";

    /// <summary>El desplegable manda null al rehacer su lista: no es una elección y se ignora (si no, se perdería el efecto).</summary>
    public string Effect
    {
        get => _effect;
        set
        {
            if (value is null)
            {
                OnPropertyChanged();
                return;
            }

            SetProperty(ref _effect, value);
        }
    }

    [ObservableProperty] private string _giftsText = "";
    [ObservableProperty] private bool _alsoInstant = true;
    [ObservableProperty] private bool _repeat = true;
    [ObservableProperty] private string _progressText = "0/2";
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _effectText = "";

    /// <summary>Efectos que salen después del principal (se editan en la página de la meta).</summary>
    public List<HiveShock.Configuration.EditableGiftStep> MoreSteps { get; init; } = [];
}

/// <summary>
/// Fila de una lista (comando de chat, regla de bits, recompensa) con efectos que salen después del principal. El
/// editor (<see cref="Steps"/>) se despliega dentro de la tarjeta y edita <see cref="MoreSteps"/> en su sitio.
/// </summary>
public abstract class MoreStepsRow : ObservableObject
{
    /// <summary>Efectos que salen después del principal, en orden.</summary>
    public List<HiveShock.Configuration.EditableGiftStep> MoreSteps { get; init; } = [];

    /// <summary>El editor (lo crea la lista al añadir la fila, porque necesita los efectos del juego).</summary>
    public EffectStepList? Steps { get; private set; }

    /// <summary>Algo cambió en los efectos adicionales (para guardar).</summary>
    public event Action? StepsChanged;

    public void AttachSteps(IEffectSource effects)
    {
        if (Steps != null)
        {
            return;
        }

        Steps = new EffectStepList(MoreSteps, effects);
        Steps.Changed += () => StepsChanged?.Invoke();
        OnPropertyChanged(nameof(Steps));
    }
}
