using CommunityToolkit.Mvvm.ComponentModel;
using HiveShock.Configuration;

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
    [ObservableProperty] private string _effectText = "";

    /// <summary>El efecto elegido no existe en el juego activo: se avisa en vez de cambiarlo a escondidas.</summary>
    [ObservableProperty] private bool _effectMissing;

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
                parts.Add($"desde ×{MinCount}");
            }

            if (Each)
            {
                parts.Add("uno por unidad");
            }

            if (Diamonds is > 0)
            {
                parts.Add($"{Diamonds} 💎");
            }

            return string.Join(" · ", parts);
        }
    }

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

public sealed partial class ChatMapRow : ObservableObject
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


    /// <summary>Efectos adicionales (se configuran en el escritorio): aquí no se editan, pero se conservan al guardar.</summary>
    public List<HiveShock.Configuration.EditableGiftStep> MoreSteps { get; init; } = [];
}

public sealed partial class BitsMapRow : ObservableObject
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


    /// <summary>Efectos adicionales (se configuran en el escritorio): aquí no se editan, pero se conservan al guardar.</summary>
    public List<HiveShock.Configuration.EditableGiftStep> MoreSteps { get; init; } = [];
}

/// <summary>Recompensa de puntos del canal de Twitch → efecto.</summary>
public sealed partial class RewardMapRow : ObservableObject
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

    /// <summary>
    /// Efectos adicionales configurados en el escritorio. Aquí no se editan, pero se conservan al guardar
    /// para no borrarlos.
    /// </summary>
    public List<HiveShock.Configuration.EditableGiftStep> MoreSteps { get; init; } = [];

    public void RepaintSelection() => OnPropertyChanged(nameof(RewardId));
}

/// <summary>Una recompensa del canal en el desplegable.</summary>
public sealed record RewardOption(string Id, string Title, int Cost, bool IsManageable = false)
{
    /// <summary>«· HiveShock»: creada desde el escritorio, devuelve los puntos y se pausa sola.</summary>
    public string Display => $"{Title} · {Cost:N0} puntos{(IsManageable ? " · HiveShock" : "")}";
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

    /// <summary>Efectos adicionales (se configuran en el escritorio): aquí no se editan, pero se conservan al guardar.</summary>
    public List<HiveShock.Configuration.EditableGiftStep> MoreSteps { get; init; } = [];
}
