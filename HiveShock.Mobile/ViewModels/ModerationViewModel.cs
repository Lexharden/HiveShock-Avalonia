using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HiveShock.Live;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels;

/// <summary>Quien activó un efecto hace poco (para poder bloquearlo con un toque).</summary>
public sealed class RecentViewerRow
{
    public required ViewerActivity Activity { get; init; }
    public required bool IsBlocked { get; init; }

    public string Name => Activity.Viewer.Label;
    public string Detail => $"{Platform(Activity.Viewer.PortId)} · {Activity.What} · {Activity.AtUtc.ToLocalTime():HH:mm}";
    public bool CanBlock => !IsBlocked && Activity.Viewer.IsIdentified;

    internal static string Platform(string portId) => portId switch
    {
        LivePortIds.TikTok => "TikTok",
        LivePortIds.Twitch => "Twitch",
        _ => portId,
    };
}

public sealed class BlockedRow
{
    public required BlockedViewer Viewer { get; init; }

    public string Name => Viewer.Identity.Label;
    public string Detail => Loc.T("mobile.ui.blocked_since", RecentViewerRow.Platform(Viewer.PortId), Viewer.AddedUtc.ToLocalTime().ToString("dd/MM HH:mm"));
}

/// <summary>
/// Ajustes → Moderación: lo último que activó efectos (con «Bloquear») y la lista de bloqueados. Los bloqueados
/// no activan nada en el juego, en ninguna plataforma.
/// </summary>
public sealed partial class ModerationViewModel : ObservableObject
{
    private readonly ViewerGuard _guard;

    public ModerationViewModel(ViewerGuard guard)
    {
        _guard = guard;
        _guard.Changed += () => Dispatcher.UIThread.Post(Refresh);
        Refresh();
    }

    public ObservableCollection<RecentViewerRow> Recent { get; } = [];
    public ObservableCollection<BlockedRow> Blocked { get; } = [];

    [ObservableProperty] private string _handleToBlock = "";
    [ObservableProperty] private bool _blockOnTwitch;

    public bool HasRecent => Recent.Count > 0;
    public bool HasBlocked => Blocked.Count > 0;
    /// <summary>Cambió el idioma: los textos calculados se vuelven a pedir.</summary>
    public void Relocalize() => OnPropertyChanged(string.Empty);

    public string BlockedTitle => Blocked.Count == 0 ? Loc.T("mobile.ui.blocked_title") : Loc.T("mobile.ui.blocked_title_count", Blocked.Count);

    public void Refresh()
    {
        Recent.Clear();
        foreach (var activity in _guard.Recent)
        {
            Recent.Add(new RecentViewerRow { Activity = activity, IsBlocked = _guard.IsBlocked(activity.Viewer) });
        }

        Blocked.Clear();
        foreach (var viewer in _guard.Blocked)
        {
            Blocked.Add(new BlockedRow { Viewer = viewer });
        }

        OnPropertyChanged(nameof(HasRecent));
        OnPropertyChanged(nameof(HasBlocked));
        OnPropertyChanged(nameof(BlockedTitle));
    }

    [RelayCommand]
    private void Block(RecentViewerRow? row)
    {
        if (row is { CanBlock: true })
        {
            _guard.Block(row.Activity.Viewer);
        }
    }

    [RelayCommand]
    private void Unblock(BlockedRow? row)
    {
        if (row != null)
        {
            _guard.Unblock(row.Viewer.Id);
        }
    }

    [RelayCommand]
    private void BlockHandle()
    {
        var handle = HandleToBlock.Trim().TrimStart('@');
        if (handle.Length == 0)
        {
            return;
        }

        if (_guard.BlockHandle(BlockOnTwitch ? LivePortIds.Twitch : LivePortIds.TikTok, handle))
        {
            HandleToBlock = "";
        }
    }
}
