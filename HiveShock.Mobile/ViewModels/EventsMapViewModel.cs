using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Configuration;
using HiveShock.Live;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels;

/// <summary>
/// Reglas → Eventos, Metas, Chat y Twitch. Cada cambio se guarda solo (<see cref="MainViewModel.ScheduleSave"/>).
/// </summary>
public sealed partial class EventsMapViewModel : ObservableObject
{
    /// <summary>Propiedades que son estado de la pantalla, no reglas: cambiarlas no guarda nada.</summary>
    private static readonly HashSet<string> UiOnly =
    [
        nameof(SelectedCommand), nameof(SelectedTwitchCommand), nameof(SelectedBitsRule), nameof(SelectedReward),
        nameof(SelectedGoal), nameof(HasGoalSelection), nameof(ChannelRewardsStatus), nameof(ChannelRewardsBusy),
        nameof(EffectsWithNone), nameof(ConfirmingGoalDelete), nameof(HasGoals), nameof(HasChatCommands),
        nameof(HasTwitchCommands), nameof(HasBits), nameof(HasRewards), nameof(SelectedGoalSteps),
        nameof(LikesSteps), nameof(FollowSteps), nameof(ShareSteps), nameof(TwitchFollowSteps),
    ];

    /// <summary>Cambios de las filas que son de la pantalla (no se guardan).</summary>
    private static readonly HashSet<string> RowUiOnly =
    [
        nameof(MoreStepsRow.Steps),
    ];

    private readonly List<EditableGiftStep> _likesMore = [];
    private readonly List<EditableGiftStep> _followMore = [];
    private readonly List<EditableGiftStep> _shareMore = [];
    private readonly List<EditableGiftStep> _twitchFollowMore = [];

    private readonly MainViewModel _shell;
    private bool _loading;

    public EventsMapViewModel(MainViewModel shell)
    {
        _shell = shell;
        PropertyChanged += (_, e) =>
        {
            if (!_loading && e.PropertyName is { } name && !UiOnly.Contains(name))
            {
                _shell.ScheduleSave();
            }
        };
        Watch(ChatCommands, nameof(HasChatCommands));
        Watch(TwitchChatCommands, nameof(HasTwitchCommands));
        Watch(TwitchBits, nameof(HasBits));
        Watch(TwitchRewards, nameof(HasRewards));
        Watch(Goals, nameof(HasGoals));
    }

    [ObservableProperty] private bool _confirmingGoalDelete;

    public bool HasGoals => Goals.Count > 0;
    public bool HasChatCommands => ChatCommands.Count > 0;
    public bool HasTwitchCommands => TwitchChatCommands.Count > 0;
    public bool HasBits => TwitchBits.Count > 0;
    public bool HasRewards => TwitchRewards.Count > 0;

    /// <summary>La vista abre el editor de la meta elegida.</summary>
    public event Action? EditGoalRequested;

    /// <summary>La vista vuelve atrás (tras borrar la meta).</summary>
    public event Action? CloseRequested;

    /// <summary>Sigue una lista: añadir, quitar o cambiar una fila guarda solo.</summary>
    private void Watch<T>(ObservableCollection<T> list, string hasProperty) where T : INotifyPropertyChanged
    {
        list.CollectionChanged += (_, e) =>
        {
            foreach (var row in e.OldItems?.OfType<T>() ?? [])
            {
                row.PropertyChanged -= OnRowChanged;
                if (row is MoreStepsRow old)
                {
                    old.StepsChanged -= OnStepsChanged;
                }
            }

            foreach (var row in e.NewItems?.OfType<T>() ?? [])
            {
                row.PropertyChanged += OnRowChanged;
                if (row is MoreStepsRow added)
                {
                    added.AttachSteps(_shell);
                    added.StepsChanged += OnStepsChanged;
                }
            }

            OnPropertyChanged(hasProperty);
            if (!_loading)
            {
                _shell.ScheduleSave();
            }
        };
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_loading || e.PropertyName is nameof(GoalMapRow.ProgressText) or nameof(GoalMapRow.Progress)
                or nameof(GoalMapRow.EffectText) or nameof(GoalMapRow.GoalId)
            || (e.PropertyName is { } name && RowUiOnly.Contains(name)))
        {
            return;
        }

        if (sender is GoalMapRow goal && e.PropertyName is nameof(GoalMapRow.Effect) or nameof(GoalMapRow.NeedText))
        {
            DescribeGoal(goal);
        }

        _shell.ScheduleSave();
    }

    [ObservableProperty] private string _likesEveryText = "0";
    private string _likesEffect = "";
    private string _followEffect = "";
    private string _shareEffect = "";
    private string _twitchFollowEffect = "";

    // Los desplegables mandan null al rehacer su lista: no es una elección y se ignora. Si no, el guardado
    // automático borraría el efecto de seguidores, likes… solo por abrir la pantalla.
    public string LikesEffect { get => _likesEffect; set => SetEffect(ref _likesEffect, value); }
    public string FollowEffect { get => _followEffect; set => SetEffect(ref _followEffect, value); }
    public string ShareEffect { get => _shareEffect; set => SetEffect(ref _shareEffect, value); }
    public string TwitchFollowEffect { get => _twitchFollowEffect; set => SetEffect(ref _twitchFollowEffect, value); }

    private void SetEffect(ref string field, string? value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (value is null)
        {
            OnPropertyChanged(name);
            return;
        }

        SetProperty(ref field, value, name);
    }
    [ObservableProperty] private bool _chatEnabled;
    [ObservableProperty] private string _chatPrefix = "!";
    [ObservableProperty] private string _chatCooldownText = "30";
    [ObservableProperty] private string _chatGlobalGapText = "2";
    [ObservableProperty] private ChatMapRow? _selectedCommand;
    [ObservableProperty] private bool _twitchChatEnabled;
    [ObservableProperty] private string _twitchChatPrefix = "!";
    [ObservableProperty] private string _twitchChatCooldownText = "30";
    [ObservableProperty] private string _twitchChatGlobalGapText = "2";
    [ObservableProperty] private ChatMapRow? _selectedTwitchCommand;
    [ObservableProperty] private BitsMapRow? _selectedBitsRule;
    [ObservableProperty] private RewardMapRow? _selectedReward;
    [ObservableProperty] private string _channelRewardsStatus = "";
    [ObservableProperty] private bool _channelRewardsBusy;
    [ObservableProperty] private GoalMapRow? _selectedGoal;

    public bool HasGoalSelection => SelectedGoal != null;

    /// <summary>
    /// Efectos del juego con «Ninguno» delante. Siempre la misma colección (se rellena de nuevo al cambiar de juego):
    /// si cada lectura diera una lista nueva, los desplegables perderían su selección.
    /// </summary>
    public ObservableCollection<EffectItem> EffectsWithNone { get; } = [];

    public ObservableCollection<ChatMapRow> ChatCommands { get; } = [];
    public ObservableCollection<ChatMapRow> TwitchChatCommands { get; } = [];
    public ObservableCollection<BitsMapRow> TwitchBits { get; } = [];
    public ObservableCollection<RewardMapRow> TwitchRewards { get; } = [];

    /// <summary>Recompensas reales del canal para el desplegable (vacía hasta pulsar «Leer del canal»).</summary>
    public ObservableCollection<RewardOption> ChannelRewards { get; } = [];

    public ObservableCollection<GoalMapRow> Goals { get; } = [];

    public void NotifyEffects()
    {
        var wanted = new[] { new EffectItem { Id = "", Display = Loc.T("choice.ninguno") } }.Concat(_shell.Effects).ToList();
        var same = wanted.Count == EffectsWithNone.Count &&
                   wanted.Zip(EffectsWithNone).All(pair => pair.First.Id == pair.Second.Id && pair.First.Display == pair.Second.Display);
        if (!same)
        {
            EffectsWithNone.Clear();
            foreach (var effect in wanted)
            {
                EffectsWithNone.Add(effect);
            }
        }

        foreach (var goal in Goals)
        {
            DescribeGoal(goal);
        }

        SelectedGoalSteps?.RepaintEffects();
        foreach (var steps in new[] { LikesSteps, FollowSteps, ShareSteps, TwitchFollowSteps })
        {
            steps?.RepaintEffects();
        }

        foreach (var row in ChatCommands.Concat<MoreStepsRow>(TwitchChatCommands).Concat(TwitchBits).Concat(TwitchRewards))
        {
            row.Steps?.RepaintEffects();
        }
    }

    /// <summary>Cambió el idioma: «Ninguno», etiquetas de los efectos y textos calculados.</summary>
    public void Relocalize()
    {
        NotifyEffects();
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Efectos que salen después del principal en likes, seguir, compartir y seguir en Twitch.</summary>
    [ObservableProperty] private EffectStepList? _likesSteps;
    [ObservableProperty] private EffectStepList? _followSteps;
    [ObservableProperty] private EffectStepList? _shareSteps;
    [ObservableProperty] private EffectStepList? _twitchFollowSteps;

    private void OnStepsChanged()
    {
        if (!_loading)
        {
            _shell.ScheduleSave();
        }
    }

    private EffectStepList EventSteps(List<EditableGiftStep> target, IEnumerable<EditableGiftStep> from)
    {
        target.Clear();
        target.AddRange(from.Select(CloneStep));
        var steps = new EffectStepList(target, _shell);
        steps.Changed += OnStepsChanged;
        return steps;
    }

    private static EditableGiftStep CloneStep(EditableGiftStep s) => new()
    {
        Effect = s.Effect,
        DelaySec = s.DelaySec,
        Params = new Dictionary<string, double>(s.Params, StringComparer.OrdinalIgnoreCase),
    };

    private static void WriteSteps(List<EditableGiftStep> target, List<EditableGiftStep> from)
    {
        target.Clear();
        target.AddRange(from.Where(s => !string.IsNullOrWhiteSpace(s.Effect)).Select(CloneStep));
    }

    private void DescribeGoal(GoalMapRow goal) => goal.EffectText = _shell.EffectLabel(goal.Effect);

    /// <summary>Efectos que se lanzan después del principal en la meta abierta.</summary>
    [ObservableProperty] private EffectStepList? _selectedGoalSteps;

    partial void OnSelectedGoalChanged(GoalMapRow? value)
    {
        OnPropertyChanged(nameof(HasGoalSelection));
        if (SelectedGoalSteps != null)
        {
            SelectedGoalSteps.Changed -= OnGoalStepsChanged;
        }

        SelectedGoalSteps = value is null ? null : new EffectStepList(value.MoreSteps, _shell);
        if (SelectedGoalSteps != null)
        {
            SelectedGoalSteps.Changed += OnGoalStepsChanged;
        }
    }

    private void OnGoalStepsChanged()
    {
        if (!_loading)
        {
            _shell.ScheduleSave();
        }
    }

    public void LoadFrom(GiftFileEditor editor)
    {
        _loading = true;
        try
        {
            Load(editor);
        }
        finally
        {
            _loading = false;
        }

        NotifyEffects();
    }

    private void Load(GiftFileEditor editor)
    {
        LikesEveryText = editor.LikesEvery.ToString();
        LikesEffect = editor.LikesEffect;
        FollowEffect = editor.FollowEffect;
        ShareEffect = editor.ShareEffect;
        LikesSteps = EventSteps(_likesMore, editor.LikesMore);
        FollowSteps = EventSteps(_followMore, editor.FollowMore);
        ShareSteps = EventSteps(_shareMore, editor.ShareMore);
        ChatEnabled = editor.ChatEnabled;
        ChatPrefix = editor.ChatPrefix;
        ChatCooldownText = editor.ChatCooldownSec.ToString();
        ChatGlobalGapText = editor.ChatGlobalGapSec.ToString();
        ChatCommands.Clear();
        foreach (var cmd in editor.ChatCommands)
        {
            ChatCommands.Add(new ChatMapRow { Word = cmd.Word, Effect = cmd.Effect, MoreSteps = [.. cmd.MoreSteps] });
        }

        SelectedCommand = ChatCommands.FirstOrDefault();

        TwitchFollowEffect = editor.TwitchFollowEffect;
        TwitchFollowSteps = EventSteps(_twitchFollowMore, editor.TwitchFollowMore);
        TwitchChatEnabled = editor.TwitchChatEnabled;
        TwitchChatPrefix = editor.TwitchChatPrefix;
        TwitchChatCooldownText = editor.TwitchChatCooldownSec.ToString();
        TwitchChatGlobalGapText = editor.TwitchChatGlobalGapSec.ToString();
        TwitchChatCommands.Clear();
        foreach (var cmd in editor.TwitchChatCommands)
        {
            TwitchChatCommands.Add(new ChatMapRow { Word = cmd.Word, Effect = cmd.Effect, MoreSteps = [.. cmd.MoreSteps] });
        }

        SelectedTwitchCommand = TwitchChatCommands.FirstOrDefault();

        TwitchBits.Clear();
        foreach (var bit in editor.TwitchBits)
        {
            TwitchBits.Add(new BitsMapRow
            {
                MinText = Math.Max(1, bit.Min).ToString(),
                Effect = bit.Effect,
                MoreSteps = [.. bit.MoreSteps],
                OverlayName = bit.OverlayName,
                ShowInOverlay = bit.ShowInOverlay,
            });
        }

        SelectedBitsRule = TwitchBits.FirstOrDefault();

        TwitchRewards.Clear();
        foreach (var reward in editor.TwitchRewards)
        {
            var row = NewRewardRow(reward.RewardId, reward.Title, reward.Effect, reward.MoreSteps);
            row.OverlayName = reward.OverlayName;
            row.ShowInOverlay = reward.ShowInOverlay;
            TwitchRewards.Add(row);
        }

        SelectedReward = TwitchRewards.FirstOrDefault();

        Goals.Clear();
        foreach (var goal in editor.Goals)
        {
            Goals.Add(new GoalMapRow
            {
                GoalId = goal.Id,
                Label = goal.Label,
                NeedText = Math.Max(1, goal.Need).ToString(),
                Effect = goal.Effect,
                GiftsText = goal.GiftsText,
                AlsoInstant = goal.AlsoInstant,
                Repeat = goal.Repeat,
                MoreSteps = [.. goal.MoreSteps],
            });
        }

        SelectedGoal = null;
        RefreshGoalProgress();
    }

    public void ApplyTo(GiftFileEditor editor)
    {
        editor.LikesEvery = int.TryParse(LikesEveryText.Trim(), out var n) ? Math.Max(0, n) : 0;
        editor.LikesEffect = LikesEffect ?? "";
        editor.FollowEffect = FollowEffect ?? "";
        editor.ShareEffect = ShareEffect ?? "";
        WriteSteps(editor.LikesMore, _likesMore);
        WriteSteps(editor.FollowMore, _followMore);
        WriteSteps(editor.ShareMore, _shareMore);
        editor.ChatEnabled = ChatEnabled;
        editor.ChatPrefix = string.IsNullOrWhiteSpace(ChatPrefix) ? "!" : ChatPrefix.Trim();
        editor.ChatCooldownSec = ParseWaitSec(ChatCooldownText, 30);
        editor.ChatGlobalGapSec = ParseWaitSec(ChatGlobalGapText, 2);
        editor.ChatCommands.Clear();
        foreach (var cmd in ChatCommands)
        {
            editor.ChatCommands.Add(new EditableChatCommand { Word = cmd.Word, Effect = cmd.Effect, MoreSteps = [.. cmd.MoreSteps] });
        }

        editor.TwitchFollowEffect = TwitchFollowEffect ?? "";
        WriteSteps(editor.TwitchFollowMore, _twitchFollowMore);
        editor.TwitchChatEnabled = TwitchChatEnabled;
        editor.TwitchChatPrefix = string.IsNullOrWhiteSpace(TwitchChatPrefix) ? "!" : TwitchChatPrefix.Trim();
        editor.TwitchChatCooldownSec = ParseWaitSec(TwitchChatCooldownText, 30);
        editor.TwitchChatGlobalGapSec = ParseWaitSec(TwitchChatGlobalGapText, 2);
        editor.TwitchChatCommands.Clear();
        foreach (var cmd in TwitchChatCommands)
        {
            editor.TwitchChatCommands.Add(new EditableChatCommand { Word = cmd.Word, Effect = cmd.Effect, MoreSteps = [.. cmd.MoreSteps] });
        }

        editor.TwitchBits.Clear();
        foreach (var bit in TwitchBits)
        {
            if (!int.TryParse(bit.MinText.Trim(), out var min) || min < 1)
            {
                continue;
            }

            editor.TwitchBits.Add(new EditableBitsRule
            {
                Min = min,
                Effect = bit.Effect ?? "",
                MoreSteps = [.. bit.MoreSteps],
                OverlayName = bit.OverlayName ?? "",
                ShowInOverlay = bit.ShowInOverlay,
            });
        }

        editor.TwitchRewards.Clear();
        foreach (var reward in TwitchRewards)
        {
            editor.TwitchRewards.Add(new EditableTwitchReward
            {
                RewardId = reward.RewardId ?? "",
                Title = reward.Title ?? "",
                Effect = reward.Effect ?? "",
                MoreSteps = [.. reward.MoreSteps],
                OverlayName = reward.OverlayName ?? "",
                ShowInOverlay = reward.ShowInOverlay,
            });
        }

        editor.Goals.Clear();
        foreach (var row in Goals)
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
                GiftsText = row.GiftsText ?? "",
                AlsoInstant = row.AlsoInstant,
                Repeat = row.Repeat,
                MoreSteps = [.. row.MoreSteps],
            });
        }
    }

    public void RefreshGoalProgress()
    {
        var snaps = _shell.Runtime.Goals.Snapshots();
        foreach (var row in Goals)
        {
            var snap = Match(snaps, row);
            row.ProgressText = snap?.ProgressText ?? $"0/{ParseNeed(row)}";
            row.Progress = snap is null || snap.Need <= 0
                ? 0
                : Math.Clamp(snap.Closed && !snap.Repeat ? 1 : snap.Count / (double)snap.Need, 0, 1);
            if (snap != null && string.IsNullOrWhiteSpace(row.GoalId))
            {
                row.GoalId = snap.Id;
            }
        }
    }

    [RelayCommand]
    private void AddCommand() => AddChat(ChatCommands, row => SelectedCommand = row);

    [RelayCommand]
    private void RemoveCommand(ChatMapRow? row)
    {
        if (row != null)
        {
            ChatCommands.Remove(row);
        }
    }

    [RelayCommand]
    private void AddTwitchCommand() => AddChat(TwitchChatCommands, row => SelectedTwitchCommand = row);

    [RelayCommand]
    private void RemoveTwitchCommand(ChatMapRow? row)
    {
        if (row != null)
        {
            TwitchChatCommands.Remove(row);
        }
    }

    [RelayCommand]
    private void AddBitsRule()
    {
        var row = new BitsMapRow { MinText = "1", Effect = _shell.DefaultEffectId() };
        TwitchBits.Add(row);
        SelectedBitsRule = row;
    }

    [RelayCommand]
    private void RemoveBitsRule(BitsMapRow? row)
    {
        if (row != null)
        {
            TwitchBits.Remove(row);
        }
    }

    [RelayCommand]
    private void AddReward()
    {
        var used = TwitchRewards.Select(r => r.RewardId).Where(id => id.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var next = ChannelRewards.FirstOrDefault(c => !used.Contains(c.Id));
        var row = NewRewardRow(next?.Id ?? "", next?.Title ?? "", _shell.DefaultEffectId(), []);
        TwitchRewards.Add(row);
        SelectedReward = row;
    }

    [RelayCommand]
    private void RemoveReward(RewardMapRow? row)
    {
        if (row != null)
        {
            TwitchRewards.Remove(row);
        }
    }

    [RelayCommand]
    private async Task LoadChannelRewardsAsync()
    {
        if (ChannelRewardsBusy)
        {
            return;
        }

        ChannelRewardsBusy = true;
        ChannelRewardsStatus = Loc.T("mobile.ui.leyendo_las_recompensas_del_canal");
        try
        {
            var result = await _shell.Runtime.ListTwitchRewardsAsync().ConfigureAwait(true);
            ChannelRewards.Clear();
            foreach (var reward in result.Rewards)
            {
                ChannelRewards.Add(new RewardOption(reward.Id, reward.Title, reward.Cost, reward.IsManageable));
            }

            foreach (var row in TwitchRewards)
            {
                row.RepaintSelection();
            }

            ChannelRewardsStatus = result.Availability == TwitchRewardsAvailability.Ok && result.Message.Length == 0
                ? Loc.Instance.Plural("mobile.ui.rewards_in_channel", result.Rewards.Count)
                : result.Message;
        }
        finally
        {
            ChannelRewardsBusy = false;
        }
    }

    private RewardMapRow NewRewardRow(string rewardId, string title, string effect, IEnumerable<EditableGiftStep> more)
    {
        var row = new RewardMapRow { RewardId = rewardId, Title = title, Effect = effect, MoreSteps = [.. more] };
        // Elegir otra recompensa en el desplegable trae su nombre (lo que se usa si algún día cambia de id).
        row.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RewardMapRow.RewardId) &&
                ChannelRewards.FirstOrDefault(c => string.Equals(c.Id, row.RewardId, StringComparison.OrdinalIgnoreCase))
                    is { } picked)
            {
                row.Title = picked.Title;
            }
        };
        return row;
    }

    [RelayCommand]
    private void AddGoal()
    {
        var row = new GoalMapRow
        {
            Label = Loc.T("goals.default_label"),
            NeedText = "2",
            Effect = _shell.DefaultEffectId(),
            GiftsText = "",
            AlsoInstant = true,
            Repeat = true,
            ProgressText = "0/2",
        };
        Goals.Add(row);
        DescribeGoal(row);
        EditGoal(row);
    }

    [RelayCommand]
    private void EditGoal(GoalMapRow? row)
    {
        if (row is null)
        {
            return;
        }

        SelectedGoal = row;
        ConfirmingGoalDelete = false;
        EditGoalRequested?.Invoke();
    }

    /// <summary>Primer toque pide confirmar; el segundo borra la meta y vuelve a la lista.</summary>
    [RelayCommand]
    private void RemoveGoal()
    {
        if (SelectedGoal is null)
        {
            return;
        }

        if (!ConfirmingGoalDelete)
        {
            ConfirmingGoalDelete = true;
            return;
        }

        ConfirmingGoalDelete = false;
        Goals.Remove(SelectedGoal);
        SelectedGoal = null;
        CloseRequested?.Invoke();
    }

    [RelayCommand]
    private void CancelGoalDelete() => ConfirmingGoalDelete = false;

    [RelayCommand]
    private void ResetGoal()
    {
        if (SelectedGoal is null)
        {
            return;
        }

        var id = SelectedGoal.GoalId;
        if (string.IsNullOrWhiteSpace(id))
        {
            id = Match(_shell.Runtime.Goals.Snapshots(), SelectedGoal)?.Id ?? "";
        }

        if (!string.IsNullOrWhiteSpace(id))
        {
            _shell.Runtime.Goals.Reset(id);
        }

        SelectedGoal.ProgressText = $"0/{ParseNeed(SelectedGoal)}";
    }

    [RelayCommand]
    private async Task SimulateGoalAsync()
    {
        if (SelectedGoal is null)
        {
            return;
        }

        try
        {
            _shell.SaveNow();
            RefreshGoalProgress();
            var id = SelectedGoal.GoalId;
            if (string.IsNullOrWhiteSpace(id))
            {
                id = Match(_shell.Runtime.Goals.Snapshots(), SelectedGoal)?.Id ?? "";
            }

            if (string.IsNullOrWhiteSpace(id))
            {
                _shell.Log(Loc.T("mobile.ui.guarda_la_meta_antes_de"));
                return;
            }

            await _shell.Runtime.SimulateGoalAsync(id).ConfigureAwait(true);
            RefreshGoalProgress();
        }
        catch (Exception ex)
        {
            _shell.Log(ex.Message);
        }
    }

    private void AddChat(ObservableCollection<ChatMapRow> list, Action<ChatMapRow> select)
    {
        var row = new ChatMapRow { Word = "", Effect = _shell.DefaultEffectId() };
        list.Add(row);
        select(row);
    }

    private static int ParseWaitSec(string text, int fallback)
    {
        if (!int.TryParse((text ?? "").Trim(), out var n))
        {
            return fallback;
        }

        return Math.Clamp(n, 0, 3600);
    }

    private static GoalSnapshot? Match(IReadOnlyList<GoalSnapshot> snaps, GoalMapRow row)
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

    private static int ParseNeed(GoalMapRow row) =>
        int.TryParse(row.NeedText.Trim(), out var n) && n > 0 ? n : 2;
}
