using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Configuration;
using HiveShock.Mobile.Services;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels;

/// <summary>Un regalo del catálogo de TikTok en el buscador (con su miniatura).</summary>
public sealed class CatalogPick
{
    private Avalonia.Media.Imaging.Bitmap? _image;
    private bool _loaded;

    public CatalogPick(CatalogGift gift) => Gift = gift;

    public CatalogGift Gift { get; }
    public string Name => Gift.DisplayName;
    public string Price => Gift.Diamonds is > 0 ? $"{Gift.Diamonds} 💎" : "";

    public Avalonia.Media.Imaging.Bitmap? Image
    {
        get
        {
            if (!_loaded)
            {
                _loaded = true;
                _image = GiftImageCache.Load(Gift.ImagePath);
            }

            return _image;
        }
    }
}

/// <summary>Reglas → Regalos: qué hace cada regalo de TikTok. Todo cambio se guarda solo.</summary>
public sealed partial class GiftsMapViewModel : ObservableObject
{
    private const int MaxCatalogResults = 150;

    private readonly MainViewModel _shell;
    private IReadOnlyList<CatalogGift> _catalogAll = [];
    private bool _loading;
    private (GiftMapRow Row, int Index)? _lastDeleted;

    public GiftsMapViewModel(MainViewModel shell)
    {
        _shell = shell;
        Rows.CollectionChanged += OnRowsChanged;
    }

    public ObservableCollection<GiftMapRow> Rows { get; } = [];
    public ObservableCollection<CatalogPick> CatalogPicks { get; } = [];
    public ObservableCollection<EffectItem> EffectChoices => _shell.Effects;

    /// <summary>El regalo abierto en el editor.</summary>
    [ObservableProperty] private GiftMapRow? _selected;
    [ObservableProperty] private string _catalogSearch = "";
    [ObservableProperty] private string _catalogStatus = "";
    [ObservableProperty] private string _testComboText = "1";
    [ObservableProperty] private bool _canUndoDelete;
    [ObservableProperty] private string _undoText = "";
    [ObservableProperty] private bool _confirmingDelete;

    /// <summary>Efectos que se lanzan después del principal en el regalo abierto.</summary>
    [ObservableProperty] private EffectStepList? _selectedSteps;

    /// <summary>Parámetros del efecto principal del regalo abierto (p. ej. cuántos corazones).</summary>
    public ObservableCollection<EffectParamField> MainParams { get; } = [];

    public bool HasMainParams => MainParams.Count > 0;

    public bool IsEmpty => Rows.Count == 0;
    public string CountText => Loc.Instance.Plural("mobile.ui.gift_count", Rows.Count);
    public int MissingCount => Rows.Count(r => r.EffectMissing);
    public bool HasMissing => MissingCount > 0;

    /// <summary>La vista abre el editor (página) cuando se pide editar un regalo.</summary>
    public event Action? EditRequested;

    /// <summary>La vista abre el buscador del catálogo.</summary>
    public event Action? CatalogRequested;

    /// <summary>La vista vuelve atrás (tras borrar o elegir del catálogo).</summary>
    public event Action? CloseRequested;

    partial void OnCatalogSearchChanged(string value) => FilterCatalog();

    partial void OnSelectedChanged(GiftMapRow? oldValue, GiftMapRow? newValue)
    {
        if (SelectedSteps != null)
        {
            SelectedSteps.Changed -= OnStepsChanged;
        }

        SelectedSteps = newValue is null ? null : new EffectStepList(newValue.Model.MoreSteps, _shell);
        if (SelectedSteps != null)
        {
            SelectedSteps.Changed += OnStepsChanged;
        }

        RebuildMainParams();
    }

    private void OnStepsChanged()
    {
        Selected?.RefreshSummary();
        if (!_loading)
        {
            _shell.ScheduleSave();
        }
    }

    private void RebuildMainParams()
    {
        if (Selected is null)
        {
            MainParams.Clear();
        }
        else
        {
            EffectParamField.Rebuild(MainParams, Selected.Model.Params, _shell.Runtime.Effects, Selected.Effect, OnMainParamChanged);
        }

        OnPropertyChanged(nameof(HasMainParams));
    }

    private void OnMainParamChanged()
    {
        if (!_loading)
        {
            _shell.ScheduleSave();
        }
    }

    public void NotifyEffects()
    {
        foreach (var row in Rows)
        {
            Describe(row);
        }

        SelectedSteps?.RepaintEffects();
        RebuildMainParams();

        OnPropertyChanged(nameof(MissingCount));
        OnPropertyChanged(nameof(HasMissing));
    }

    public void LoadFrom(GiftFileEditor editor)
    {
        _loading = true;
        try
        {
            Rows.Clear();
            foreach (var gift in editor.Gifts)
            {
                Rows.Add(new GiftMapRow(gift));
            }

            Selected = null;
            CanUndoDelete = false;
        }
        finally
        {
            _loading = false;
        }

        NotifyEffects();
        NotifyCounts();
    }

    /// <summary>Pasa la lista al archivo tal cual: un efecto que no existe se conserva (y se avisa en la lista).</summary>
    public void ApplyTo(GiftFileEditor editor)
    {
        while (editor.Gifts.Count > 0)
        {
            editor.RemoveAt(0);
        }

        foreach (var row in Rows)
        {
            if (row.MinCount < 1)
            {
                row.MinCount = 1;
            }

            editor.Add(row.Model);
        }
    }

    [RelayCommand]
    private void Edit(GiftMapRow? row)
    {
        if (row is null)
        {
            return;
        }

        Selected = row;
        ConfirmingDelete = false;
        TestComboText = "1";
        EditRequested?.Invoke();
    }

    [RelayCommand]
    private void NewGift()
    {
        var row = new GiftMapRow(new EditableGift { Gift = Loc.T("catalog_edit.new_title"), Effect = _shell.DefaultEffectId() });
        Rows.Add(row);
        Edit(row);
    }

    /// <summary>Primer toque pide confirmar; el segundo borra (con «Deshacer» un rato).</summary>
    [RelayCommand]
    private void DeleteSelected()
    {
        if (Selected is null)
        {
            return;
        }

        if (!ConfirmingDelete)
        {
            ConfirmingDelete = true;
            return;
        }

        ConfirmingDelete = false;
        var row = Selected;
        var index = Rows.IndexOf(row);
        Rows.Remove(row);
        _lastDeleted = (row, index);
        UndoText = Loc.T("mobile.ui.removed_named", row.Name);
        CanUndoDelete = true;
        Selected = null;
        CloseRequested?.Invoke();
    }

    [RelayCommand]
    private void CancelDelete() => ConfirmingDelete = false;

    [RelayCommand]
    private void UndoDelete()
    {
        if (_lastDeleted is not { } last)
        {
            return;
        }

        Rows.Insert(Math.Clamp(last.Index, 0, Rows.Count), last.Row);
        _lastDeleted = null;
        CanUndoDelete = false;
    }

    [RelayCommand]
    private void OpenCatalog()
    {
        _shell.Runtime.ReloadCatalog();
        _catalogAll = _shell.Runtime.Catalog.ListSorted();
        CatalogSearch = "";
        FilterCatalog();
        CatalogRequested?.Invoke();
    }

    [RelayCommand]
    private void PickCatalog(CatalogPick? pick)
    {
        if (pick is null)
        {
            return;
        }

        // La vista cambia el buscador por el editor del regalo elegido (sin pasar por la lista).
        AddFromCatalog(pick.Gift);
    }

    [RelayCommand]
    private async Task TestAsync()
    {
        if (Selected is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(Selected.Effect) || Selected.EffectMissing)
        {
            _shell.Toast(Loc.T("mobile.ui.elige_que_hace_este_regalo"), error: true);
            return;
        }

        if (!int.TryParse(TestComboText.Trim(), out var combo) || combo < 1)
        {
            combo = 1;
        }

        try
        {
            _shell.SaveNow();
            _shell.Runtime.SaveGameHost(_shell.GameHost);
            await _shell.Runtime.TestGiftAsync(Selected.Model, combo).ConfigureAwait(true);
            _shell.Feed.Add(Loc.T("mobile.ui.test_combo", Selected.Name, combo), ActivityKind.Effect, Selected.Image);
            _shell.Toast(Loc.T("mobile.ui.tested_combo", Selected.Name, combo));
        }
        catch (Exception ex)
        {
            _shell.Toast(ex.Message, error: true);
        }
    }

    private void FilterCatalog()
    {
        CatalogPicks.Clear();
        var matches = _catalogAll.Where(g => g.Matches(CatalogSearch)).ToList();
        foreach (var gift in matches.Take(MaxCatalogResults))
        {
            CatalogPicks.Add(new CatalogPick(gift));
        }

        CatalogStatus = _catalogAll.Count == 0
            ? Loc.T("mobile.ui.el_catalogo_esta_vacio_se")
            : matches.Count == 0 ? Loc.T("mobile.ui.ningun_regalo_coincide")
            : matches.Count > MaxCatalogResults ? Loc.T("mobile.ui.catalog_many", matches.Count)
            : Loc.Instance.Plural("mobile.ui.gift_count", matches.Count);
    }

    private void AddFromCatalog(CatalogGift picked)
    {
        var primary = string.IsNullOrWhiteSpace(picked.PrimaryName) ? picked.DisplayName : picked.PrimaryName;
        var existing = Rows.FirstOrDefault(r =>
            (!string.IsNullOrWhiteSpace(picked.Id) && string.Equals(r.Id, picked.Id, StringComparison.OrdinalIgnoreCase)) ||
            string.Equals(r.Name, primary, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            _shell.Toast(Loc.T("mobile.ui.already_listed", existing.Name));
            Edit(existing);
            return;
        }

        var also = new List<string>();
        void AddAlias(string? name)
        {
            if (!string.IsNullOrWhiteSpace(name) &&
                !string.Equals(name, primary, StringComparison.OrdinalIgnoreCase) &&
                !also.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase)))
            {
                also.Add(name);
            }
        }

        AddAlias(picked.NameEn);
        AddAlias(picked.NameEs);
        foreach (var extra in picked.Also)
        {
            AddAlias(extra);
        }

        var row = new GiftMapRow(new EditableGift
        {
            Gift = primary,
            Id = picked.Id,
            Also = also,
            Diamonds = picked.Diamonds,
            Effect = _shell.DefaultEffectId(),
        });
        Rows.Add(row);
        Edit(row);
    }

    private void Describe(GiftMapRow row)
    {
        row.EffectMissing = !string.IsNullOrWhiteSpace(row.Effect) && !_shell.EffectExists(row.Effect);
        row.EffectText = _shell.EffectLabel(row.Effect);
        row.RefreshSummary();
    }

    /// <summary>Cambió el idioma: textos de las filas y contadores.</summary>
    public void Relocalize()
    {
        NotifyEffects();
        foreach (var row in Rows)
        {
            row.Relocalize();
        }

        OnPropertyChanged(string.Empty);
    }

    private void NotifyCounts()
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(MissingCount));
        OnPropertyChanged(nameof(HasMissing));
    }

    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var row in e.OldItems?.OfType<GiftMapRow>() ?? [])
        {
            row.PropertyChanged -= OnRowChanged;
        }

        foreach (var row in e.NewItems?.OfType<GiftMapRow>() ?? [])
        {
            row.PropertyChanged += OnRowChanged;
            Describe(row);
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            foreach (var row in Rows)
            {
                row.PropertyChanged -= OnRowChanged;
                row.PropertyChanged += OnRowChanged;
            }
        }

        NotifyCounts();
        if (!_loading)
        {
            _shell.ScheduleSave();
        }
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not GiftMapRow row)
        {
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(GiftMapRow.EffectText) or nameof(GiftMapRow.EffectMissing) or nameof(GiftMapRow.Image)
                or nameof(GiftMapRow.HasImage) or nameof(GiftMapRow.Summary) or nameof(GiftMapRow.MinCountInvalid):
                return;
            case nameof(GiftMapRow.Effect):
                Describe(row);
                if (ReferenceEquals(row, Selected))
                {
                    RebuildMainParams();
                }

                OnPropertyChanged(nameof(MissingCount));
                OnPropertyChanged(nameof(HasMissing));
                break;
        }

        if (!_loading)
        {
            _shell.ScheduleSave();
        }
    }
}
