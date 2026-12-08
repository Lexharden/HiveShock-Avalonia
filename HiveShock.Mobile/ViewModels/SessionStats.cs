using CommunityToolkit.Mvvm.ComponentModel;
using HiveShock.Localization;

namespace HiveShock.Mobile.ViewModels;

/// <summary>Quién aportó más en el directo.</summary>
public sealed record TopViewer(int Rank, string Name, int Diamonds)
{
    public string Display => $"{Name}";
    public string Value => SessionStats.Compact(Diamonds);
}

/// <summary>
/// Resumen del directo en curso: regalos, diamantes, seguidores nuevos, efectos lanzados y quién más aportó.
/// Se reinicia al conectar. Se alimenta desde el hilo de la interfaz.
/// </summary>
public sealed partial class SessionStats : ObservableObject
{
    private readonly Dictionary<string, int> _byViewer = new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty] private int _gifts;
    [ObservableProperty] private int _diamonds;
    [ObservableProperty] private int _follows;
    [ObservableProperty] private int _effects;
    [ObservableProperty] private IReadOnlyList<TopViewer> _top = [];

    public string DiamondsText => Compact(Diamonds);
    public bool HasTop => Top.Count > 0;

    partial void OnDiamondsChanged(int value) => OnPropertyChanged(nameof(DiamondsText));

    partial void OnTopChanged(IReadOnlyList<TopViewer> value) => OnPropertyChanged(nameof(HasTop));

    public void Reset()
    {
        _byViewer.Clear();
        Gifts = 0;
        Diamonds = 0;
        Follows = 0;
        Effects = 0;
        Top = [];
    }

    /// <param name="diamonds">Precio de un regalo si se conoce.</param>
    public void AddGift(string viewer, int count, int? diamonds)
    {
        count = Math.Max(1, count);
        Gifts += count;
        if (diamonds is not > 0)
        {
            return;
        }

        var value = diamonds.Value * count;
        Diamonds += value;
        var key = string.IsNullOrWhiteSpace(viewer) ? Loc.T("sample.someone") : viewer.Trim();
        _byViewer[key] = _byViewer.GetValueOrDefault(key) + value;
        Top = _byViewer
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .Select((kv, i) => new TopViewer(i + 1, kv.Key, kv.Value))
            .ToList();
    }

    public void AddFollow() => Follows++;

    public void AddEffect() => Effects++;

    /// <summary>1 234 → «1.2k», 1 500 000 → «1.5M».</summary>
    public static string Compact(int value) => value switch
    {
        >= 1_000_000 => $"{value / 1_000_000d:0.#}M",
        >= 10_000 => $"{value / 1000d:0}k",
        >= 1_000 => $"{value / 1000d:0.#}k",
        _ => value.ToString(),
    };
}
