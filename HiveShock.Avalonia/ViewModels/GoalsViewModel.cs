using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Configuration;
using HiveShock.Live;
using HiveShock.Localization;

namespace HiveShock.Avalonia.ViewModels;

public sealed partial class GoalsViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;

    public GoalsViewModel(MainViewModel shell)
    {
        _shell = shell;
        _shell.Runtime.Goals.Changed += (_, _) =>
            Dispatcher.UIThread.Post(RefreshProgress);
        // El progreso y el id se actualizan solos al guardar/jugar: no son ediciones del usuario.
        _shell.Gifts.AutoSaver.Track(Rows, name =>
            name is nameof(GoalRowViewModel.ProgressText) or nameof(GoalRowViewModel.Closed)
                or nameof(GoalRowViewModel.GoalId));
    }

    public SaveStatusViewModel SaveStatus => _shell.Gifts.SaveStatus;

    [ObservableProperty] private GoalRowViewModel? _selected;

    public IEnumerable<EffectChoice> EffectsWithNone =>
        new EffectChoice[] { new("", Loc.T("common.none")) }.Concat(_shell.EffectChoices);

    public ObservableCollection<GoalRowViewModel> Rows { get; } = [];

    /// <summary>Selección múltiple de la lista (Ctrl/Mayús+clic).</summary>
    public ObservableCollection<GoalRowViewModel> SelectedRows { get; } = [];

    public void NotifyEffects() => OnPropertyChanged(nameof(EffectsWithNone));

    private StepListViewModel NewSteps(IEnumerable<EditableGiftStep> steps)
    {
        var list = new StepListViewModel(() => _shell.Runtime.Effects, _shell.EffectChoices);
        list.Load(steps);
        return list;
    }

    public void LoadFromEditor(GiftFileEditor editor)
    {
        // Lo que se ofrecía deshacer eran filas de antes de recargar: ya no valen.
        _shell.Undo.Dismiss();
        using var _ = _shell.Gifts.AutoSaver.Suppress();
        Rows.Clear();
        foreach (var goal in editor.Goals)
        {
            var row = new GoalRowViewModel
            {
                GoalId = goal.Id,
                Label = goal.Label,
                NeedText = Math.Max(1, goal.Need).ToString(),
                Effect = goal.Effect,
                GiftsText = goal.GiftsText,
                AlsoInstant = goal.AlsoInstant,
                Repeat = goal.Repeat,
            };
            row.AttachSteps(NewSteps(goal.MoreSteps));
            Rows.Add(row);
        }

        Selected = Rows.FirstOrDefault();
        RefreshProgress();
    }

    public void ApplyToEditor(GiftFileEditor editor)
    {
        editor.Goals.Clear();
        foreach (var row in Rows)
        {
            if (!int.TryParse(row.NeedText.Trim(), out var need) || need < 1)
            {
                continue;
            }

            editor.Goals.Add(new EditableGiftGoal
            {
                Id = row.GoalId ?? "",
                Label = row.Label ?? "",
                Need = need,
                Effect = row.Effect ?? "",
                MoreSteps = row.Steps?.Model.ToList() ?? [],
                GiftsText = row.GiftsText ?? "",
                AlsoInstant = row.AlsoInstant,
                Repeat = row.Repeat,
            });
        }
    }

    public void RefreshProgress()
    {
        var snaps = _shell.Runtime.Goals.Snapshots();
        foreach (var row in Rows)
        {
            var snap = Match(snaps, row);
            if (snap == null)
            {
                row.ProgressText = $"0/{ParseNeed(row)}";
                row.Closed = false;
                continue;
            }

            row.ProgressText = snap.ProgressText;
            row.Closed = snap.Closed;
            if (string.IsNullOrWhiteSpace(row.GoalId))
            {
                row.GoalId = snap.Id;
            }
        }
    }

    [RelayCommand]
    private void Add()
    {
        var effect = _shell.EffectChoices.FirstOrDefault(e =>
                         string.Equals(e.Id, "delete_save", StringComparison.OrdinalIgnoreCase))?.Id
                     ?? _shell.EffectChoices.FirstOrDefault()?.Id
                     ?? "";
        var row = new GoalRowViewModel
        {
            Label = Loc.T("goals.default_label"),
            NeedText = "2",
            Effect = effect,
            GiftsText = "Galaxy",
            AlsoInstant = true,
            Repeat = true,
            ProgressText = "0/2",
        };
        row.AttachSteps(NewSteps([]));
        Rows.Add(row);
        Selected = row;
    }

    [RelayCommand]
    private async Task AddGiftFromCatalogAsync(GoalRowViewModel? row)
    {
        row ??= Selected;
        if (row == null)
        {
            return;
        }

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

        var name = string.IsNullOrWhiteSpace(picked.PrimaryName) ? picked.DisplayName : picked.PrimaryName;
        var keys = (row.GiftsText ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        if (keys.Any(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase) ||
                          (!string.IsNullOrWhiteSpace(picked.Id) &&
                           string.Equals(k, picked.Id, StringComparison.OrdinalIgnoreCase))))
        {
            return;
        }

        keys.Add(name);
        row.GiftsText = string.Join(", ", keys);
        Selected = row;
    }

    [RelayCommand]
    private void Remove() =>
        _shell.Undo.RemoveWithUndo(Rows, UndoBarViewModel.Targets(SelectedRows, Selected),
            r => Loc.T("goals.goal_removed", r.Label), n => Loc.T("goals.goals_removed", n), r => Selected = r);

    [RelayCommand]
    private void ResetSelected()
    {
        if (Selected == null)
        {
            return;
        }

        var id = Selected.GoalId;
        if (string.IsNullOrWhiteSpace(id))
        {
            var snap = Match(_shell.Runtime.Goals.Snapshots(), Selected);
            id = snap?.Id ?? "";
        }

        if (!string.IsNullOrWhiteSpace(id))
        {
            _shell.Runtime.Goals.Reset(id);
        }

        Selected.ProgressText = $"0/{ParseNeed(Selected)}";
        Selected.Closed = false;
    }

    [RelayCommand]
    private async Task Simulate()
    {
        if (Selected == null)
        {
            return;
        }

        try
        {
            if (string.IsNullOrWhiteSpace(Selected.GoalId) ||
                !_shell.Runtime.Goals.Snapshots().Any(s =>
                    string.Equals(s.Id, Selected.GoalId, StringComparison.OrdinalIgnoreCase)))
            {
                _shell.Gifts.AutoSaver.SaveNow();
                RefreshProgress();
            }

            var id = Selected.GoalId;
            if (string.IsNullOrWhiteSpace(id))
            {
                var snap = _shell.Runtime.Goals.Snapshots().FirstOrDefault(s =>
                    string.Equals(s.Label, Selected.Label, StringComparison.OrdinalIgnoreCase));
                id = snap?.Id ?? "";
            }

            if (string.IsNullOrWhiteSpace(id))
            {
                _shell.Dialogs.Warn(Loc.T("goals.title"), Loc.T("goals.save_before_test"));
                return;
            }

            await _shell.Runtime.SimulateGoalAsync(id).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _shell.Dialogs.Error(Loc.T("goals.title"), ex.Message);
        }
    }

    [RelayCommand]
    private void Save()
    {
        _shell.Gifts.SaveManual(Loc.T("goals.title"));
    }

    private static GoalSnapshot? Match(IReadOnlyList<GoalSnapshot> snaps, GoalRowViewModel row)
    {
        if (!string.IsNullOrWhiteSpace(row.GoalId))
        {
            var byId = snaps.FirstOrDefault(s =>
                string.Equals(s.Id, row.GoalId, StringComparison.OrdinalIgnoreCase));
            if (byId != null)
            {
                return byId;
            }
        }

        if (!string.IsNullOrWhiteSpace(row.Label))
        {
            return snaps.FirstOrDefault(s =>
                string.Equals(s.Label, row.Label, StringComparison.OrdinalIgnoreCase));
        }

        return null;
    }

    private static int ParseNeed(GoalRowViewModel row) =>
        int.TryParse(row.NeedText.Trim(), out var n) && n > 0 ? n : 2;
}
