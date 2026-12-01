using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace HiveShock.Mobile.ViewModels;

public enum ActivityKind
{
    Info,
    Gift,
    Follow,
    Effect,
    Warn,
    Error,
}

/// <summary>Una línea del feed de actividad.</summary>
public sealed class ActivityItem
{
    public required DateTime At { get; init; }
    public required string Text { get; init; }
    public ActivityKind Kind { get; init; }
    public Bitmap? Image { get; init; }

    public string Time => At.ToString("HH:mm:ss");
    public bool IsGift => Kind == ActivityKind.Gift;
    public bool IsFollow => Kind == ActivityKind.Follow;
    public bool IsEffect => Kind == ActivityKind.Effect;
    public bool IsWarn => Kind is ActivityKind.Warn or ActivityKind.Error;
    public bool IsInfo => Kind == ActivityKind.Info;
    public bool HasImage => Image != null;
    public bool ShowGiftIcon => IsGift && Image == null;
}

/// <summary>
/// Feed de actividad del directo. Las líneas llegan desde cualquier hilo y a veces a cientos por segundo (lluvia de
/// likes o regalos): se encolan y se vuelcan juntas cada <see cref="FlushInterval"/>, así la pantalla no se traba.
/// </summary>
public sealed class ActivityFeed
{
    public const int MaxItems = 80;
    private static readonly TimeSpan FlushInterval = TimeSpan.FromMilliseconds(300);

    private readonly ConcurrentQueue<ActivityItem> _pending = new();
    private readonly DispatcherTimer _timer;

    public ActivityFeed()
    {
        _timer = new DispatcherTimer(FlushInterval, DispatcherPriority.Background, (_, _) => Flush());
        _timer.Start();
    }

    /// <summary>Lo más reciente primero.</summary>
    public ObservableCollection<ActivityItem> Items { get; } = [];

    /// <summary>Seguro desde cualquier hilo.</summary>
    public void Add(string text, ActivityKind kind = ActivityKind.Info, Bitmap? image = null) =>
        _pending.Enqueue(new ActivityItem { At = DateTime.Now, Text = text, Kind = kind, Image = image });

    public void Clear()
    {
        _pending.Clear();
        Items.Clear();
    }

    /// <summary>Vuelca lo pendiente (también lo usan las pruebas para no esperar al temporizador).</summary>
    public void Flush()
    {
        if (_pending.IsEmpty)
        {
            return;
        }

        var batch = new List<ActivityItem>();
        while (_pending.TryDequeue(out var item))
        {
            batch.Add(item);
        }

        // Si llegaron más de las que caben, solo cuentan las últimas.
        foreach (var item in batch.Skip(Math.Max(0, batch.Count - MaxItems)))
        {
            Items.Insert(0, item);
        }

        while (Items.Count > MaxItems)
        {
            Items.RemoveAt(Items.Count - 1);
        }
    }
}
