using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Avalonia.Services;
using HiveShock.Configuration;
using HiveShock.Hosting;
using HiveShock;
using HiveShock.Logging;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

public sealed partial class GiftsViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;
    private GiftFileEditor _editor;

    public GiftsViewModel(MainViewModel shell)
    {
        _shell = shell;
        _editor = new GiftFileEditor(shell.Runtime.GiftsPath);
        SaveStatus = new SaveStatusViewModel(shell.Prefs);
        // gifts.json es un solo archivo: regalos, metas y eventos comparten estado y guardado.
        AutoSaver = new AutoSaver(SaveStatus, SaveToDisk, "gifts.save_label");
        AutoSaver.Track(Rows, IgnoreRowProperty);
        // Un regalo recién añadido tiene que verse aunque no case con el buscador.
        Rows.CollectionChanged += (_, e) =>
        {
            if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add && IsFiltering)
            {
                Filter = "";
            }
            else
            {
                OnPropertyChanged(nameof(NoMatches));
            }
        };
        Load();
    }

    public SaveStatusViewModel SaveStatus { get; }

    public AutoSaver AutoSaver { get; }

    private static bool IgnoreRowProperty(string? name) =>
        name is nameof(GiftRowViewModel.Thumb) or nameof(GiftRowViewModel.HasParams)
            or nameof(GiftRowViewModel.ShowInstaKillHint) or nameof(GiftRowViewModel.EffectLabel)
            or nameof(GiftRowViewModel.HasExtraSteps) or nameof(GiftRowViewModel.CanAddStep)
            or nameof(GiftRowViewModel.StepSummary) or nameof(GiftRowViewModel.IsShown);

    /// <summary>Guardado desde un botón «Guardar»: muestra el error en un diálogo además de la etiqueta.</summary>
    public bool SaveManual(string title)
    {
        if (AutoSaver.SaveNow())
        {
            return true;
        }

        _shell.Dialogs.Error(title, AutoSaver.LastError ?? Loc.T("common.unknown_error"));
        return false;
    }

    public ObservableCollection<GiftRowViewModel> Rows { get; } = [];

    /// <summary>Selección múltiple de la lista (Ctrl/Mayús+clic). <see cref="Selected"/> es el que se edita.</summary>
    public ObservableCollection<GiftRowViewModel> SelectedRows { get; } = [];

    /// <summary>Texto del buscador de la lista: filtra por nombre, otros nombres o efecto.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFiltering), nameof(NoMatches))]
    private string _filter = "";

    public bool IsFiltering => !string.IsNullOrWhiteSpace(Filter);

    /// <summary>Hay regalos pero el buscador no deja ver ninguno.</summary>
    public bool NoMatches => IsFiltering && Rows.Count > 0 && !Rows.Any(r => r.IsShown);

    partial void OnFilterChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var words = (Filter ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var row in Rows)
        {
            row.IsShown = words.Length == 0 || words.All(w => Matches(row, w));
        }

        OnPropertyChanged(nameof(NoMatches));
    }

    private static bool Matches(GiftRowViewModel row, string word) =>
        row.Name.Contains(word, StringComparison.CurrentCultureIgnoreCase) ||
        row.Also.Contains(word, StringComparison.CurrentCultureIgnoreCase) ||
        row.EffectLabel.Contains(word, StringComparison.CurrentCultureIgnoreCase) ||
        row.Effect.Contains(word, StringComparison.CurrentCultureIgnoreCase);

    [RelayCommand]
    private void ClearFilter() => Filter = "";

    public IEnumerable<EditableGift> Models => Rows.Select(r => r.Model);

    public ObservableCollection<EffectChoice> EffectChoices => _shell.EffectChoices;

    [ObservableProperty] private GiftRowViewModel? _selected;
    [ObservableProperty] private string _testComboText = "1";

    public GiftFileEditor Editor => _editor;

    public bool HasSelection => Selected != null;

    partial void OnSelectedChanged(GiftRowViewModel? value) => OnPropertyChanged(nameof(HasSelection));

    public void Load()
    {
        // Lo que se ofrecía deshacer eran filas de antes de recargar: ya no valen.
        _shell.Undo.Dismiss();
        try
        {
            using var _ = AutoSaver.Suppress();
            _editor = new GiftFileEditor(_shell.Runtime.GiftsPath);
            _editor.Load();
            Rows.Clear();
            foreach (var g in _editor.Gifts)
            {
                Rows.Add(Wrap(g));
            }

            Selected = Rows.FirstOrDefault();
            _shell.Events?.LoadFromEditor(_editor);
            _shell.Goals?.LoadFromEditor(_editor);
            _shell.Overlays.RefreshGifts(Models);
            // Lo de pantalla acaba de venir de disco: un guardado en espera ya no tiene nada que escribir.
            AutoSaver.Discard();
        }
        catch (Exception ex)
        {
            BridgeLog.Warn($"gifts.json: {ex.Message}");
        }
    }

    /// <summary>Escribe gifts.json. Lanza si falla; usa <see cref="AutoSaver"/> para guardar con estado visible.</summary>
    private void SaveToDisk(bool automatic)
    {
        SyncEditorFromRows();
        _shell.Events?.ApplyToEditor(_editor);
        _shell.Goals?.ApplyToEditor(_editor);
        _editor.Save();
        _shell.Runtime.ReloadGifts();
        GiftImageLoader.ClearCache();
        foreach (var row in Rows)
        {
            row.RefreshThumb();
        }

        _shell.Studio.RefreshStats();
        _shell.Overlays.RefreshGifts(Models);
        _shell.Overlays.RefreshGoals(_shell.Runtime.Goals.Snapshots(), _shell.Prefs);
        _shell.Events?.RefreshBroken();
        if (!automatic)
        {
            BridgeLog.Info("Regalos guardados.", Activity.Of(Activity.GiftsSaved));
        }
    }

    private void SyncEditorFromRows()
    {
        while (_editor.Gifts.Count > 0)
        {
            _editor.RemoveAt(0);
        }

        foreach (var row in Rows)
        {
            if (string.IsNullOrWhiteSpace(row.Effect) || !EffectExists(row.Effect))
            {
                row.Effect = DefaultEffectId();
            }

            if (row.MinCount < 1)
            {
                row.MinCount = 1;
            }

            _editor.Add(row.Model);
        }
    }

    private GiftRowViewModel Wrap(EditableGift gift)
    {
        var row = new GiftRowViewModel(gift, _shell.Runtime.Effects, _shell.EffectChoices);
        row.EffectLabel = LabelFor(gift.Effect);
        return row;
    }

    private string LabelFor(string effect)
    {
        var hit = _shell.EffectChoices.FirstOrDefault(e =>
            string.Equals(e.Id, effect, StringComparison.OrdinalIgnoreCase));
        return hit?.Display ?? effect;
    }

    private bool EffectExists(string effectId) =>
        _shell.EffectChoices.Any(e =>
            string.Equals(e.Id, effectId, StringComparison.OrdinalIgnoreCase));

    private string DefaultEffectId()
    {
        var impulse = _shell.EffectChoices.FirstOrDefault(e =>
            string.Equals(e.Id, "impulse", StringComparison.OrdinalIgnoreCase));
        if (impulse != null)
        {
            return impulse.Id;
        }

        return _shell.EffectChoices.FirstOrDefault()?.Id ?? "";
    }

    /// <summary>Un regalo del catálogo soltado en la lista o en la pestaña Regalos (arrastrar y soltar).</summary>
    [RelayCommand(CanExecute = nameof(IsCatalogGift))]
    private void DropFromCatalog(object? payload)
    {
        if (payload is CatalogGift gift)
        {
            AddFromCatalog(gift);
        }
    }

    private static bool IsCatalogGift(object? payload) => payload is CatalogGift;

    public void AddFromCatalog(CatalogGift picked)
    {
        var primary = picked.PrimaryName;
        if (string.IsNullOrWhiteSpace(primary))
        {
            primary = picked.DisplayName;
        }

        var existing = Rows.FirstOrDefault(r =>
            (!string.IsNullOrWhiteSpace(picked.Id) &&
             string.Equals(r.Id, picked.Id, StringComparison.OrdinalIgnoreCase)) ||
            string.Equals(r.Name, primary, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            Selected = existing;
            BridgeLog.Info($"Ya estaba en regalos: {existing.Name}", Activity.Of(Activity.GiftExists, existing.Name));
            return;
        }

        var also = new List<string>();
        void AddAlias(string? name)
        {
            if (string.IsNullOrWhiteSpace(name) ||
                string.Equals(name, primary, StringComparison.OrdinalIgnoreCase) ||
                also.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            also.Add(name);
        }

        AddAlias(picked.NameEn);
        AddAlias(picked.NameEs);
        foreach (var extra in picked.Also)
        {
            AddAlias(extra);
        }

        var gift = new EditableGift
        {
            Gift = primary,
            Id = picked.Id,
            Also = also,
            Diamonds = picked.Diamonds,
            Effect = DefaultEffectId(),
            What = "",
        };
        var row = Wrap(gift);
        Rows.Add(row);
        Selected = row;
        _shell.Overlays.RefreshGifts(Models);
        BridgeLog.Info(SaveStatus.AutoSaveEnabled
            ? $"Añadido a regalos: {gift.Gift}"
            : $"Añadido a regalos: {gift.Gift} (pulsa Guardar)", Activity.Of(SaveStatus.AutoSaveEnabled ? Activity.GiftAdded : Activity.GiftAddedUnsaved, gift.Gift));
    }

    /// <summary>
    /// Deja el regalo León (Lion, 29 999 diamantes) como disparador por defecto del reinicio del equipo, si el perfil
    /// no lo tiene ya asignado a otra cosa. Devuelve un texto para mostrar al usuario.
    /// </summary>
    public string EnsureRestartGift()
    {
        const string lionId = "6369";
        var inUse = Rows.FirstOrDefault(r => SystemEffectIds.IsSystemEffect(r.Effect));
        if (inUse != null)
        {
            return Loc.T("gifts.restart_in_use", inUse.Name);
        }

        var taken = Rows.FirstOrDefault(r =>
            string.Equals(r.Id, lionId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r.Name, "Lion", StringComparison.OrdinalIgnoreCase));
        if (taken != null)
        {
            return Loc.T("gifts.restart_lion_taken", taken.EffectLabel, SystemEffectIds.RestartPcLabel);
        }

        var gift = new EditableGift
        {
            Gift = "Lion",
            Id = lionId,
            Also = ["León"],
            Diamonds = 29999,
            Effect = SystemEffectIds.RestartPc,
            What = Loc.T("gifts.restart_what"),
        };
        var row = Wrap(gift);
        Rows.Add(row);
        Selected = row;
        return Loc.T("gifts.restart_assigned");
    }

    [RelayCommand]
    private void NewGift()
    {
        var gift = new EditableGift { Gift = Loc.T("gifts.new_gift"), Effect = DefaultEffectId() };
        var row = Wrap(gift);
        Rows.Add(row);
        Selected = row;
    }

    [RelayCommand]
    private async Task FromCatalogAsync()
    {
        _shell.Runtime.ReloadCatalog();
        var list = _shell.Runtime.Catalog.ListSorted();
        if (list.Count == 0)
        {
            _shell.Dialogs.Info(Loc.T("gifts.catalog_title"), Loc.T("gifts.catalog_empty"));
            return;
        }

        var picked = await _shell.Dialogs.PickCatalogAsync(list);
        if (picked == null)
        {
            return;
        }

        AddFromCatalog(picked);
    }

    [RelayCommand]
    private void DeleteGift() =>
        _shell.Undo.RemoveWithUndo(Rows, UndoBarViewModel.Targets(SelectedRows, Selected),
            r => Loc.T("gifts.gift_removed", r.Name), n => Loc.T("gifts.gifts_removed", n), r => Selected = r);

    [RelayCommand]
    private void Reload()
    {
        GiftImageLoader.ClearCache();
        Load();
        _shell.Studio.RefreshStats();
    }

    [RelayCommand]
    private void Save()
    {
        SaveManual(OverlayTitles.Gifts);
    }

    [RelayCommand]
    private async Task TestAsync()
    {
        if (Selected == null)
        {
            _shell.Dialogs.Info(Loc.T("gifts.test_title"), Loc.T("gifts.test_pick"));
            return;
        }

        if (string.IsNullOrWhiteSpace(Selected.Effect))
        {
            _shell.Dialogs.Warn(Loc.T("gifts.test_title"), Loc.T("gifts.test_no_effect"));
            return;
        }

        if (!int.TryParse(TestComboText.Trim(), out var combo) || combo < 1)
        {
            combo = 1;
        }

        try
        {
            await _shell.Runtime.TestGiftAsync(Selected.Model, combo).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _shell.Dialogs.Error(Loc.T("gifts.test_title"), ex.Message);
        }
    }

    [RelayCommand]
    private void OpenImages()
    {
        try
        {
            GiftImages.EnsureDirectory();
            PlatformShell.OpenFolder(GiftImages.DirectoryPath);
        }
        catch (Exception ex)
        {
            _shell.Dialogs.Warn(Loc.T("gifts.images_title"), ex.Message);
        }
    }
}
