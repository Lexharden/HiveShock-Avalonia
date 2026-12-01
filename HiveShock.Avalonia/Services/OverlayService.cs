using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using HiveShock.Avalonia.Views.Overlays;
using HiveShock.Configuration;
using HiveShock.Hosting;
using HiveShock.Live;
using HiveShock.Overlays;

namespace HiveShock.Avalonia.Services;

/// <summary>Regalo de una meta tal como se dibuja en el overlay: su nombre y, si se tiene, su imagen del catálogo.</summary>
public sealed record GoalGiftInfo(string Name, string? ImagePath);

public sealed class OverlayService
{
    private CounterOverlayWindow? _counter;
    private GiftAlertOverlayWindow? _gifts;
    private GoalOverlayWindow? _goals;
    private AlertOverlayWindow? _alerts;
    private TwitchAlertOverlayWindow? _twitchAlerts;
    private TwitchBoardOverlayWindow? _twitchBoard;
    private bool _suppressClose;

    private OverlayFeed? _feed;

    public Window? Owner { get; set; }

    /// <summary>Servidor local que sirve los overlays a la «Fuente de navegador» de OBS.</summary>
    public WebOverlayServer Web { get; } = new();

    public OverlayFeed? Feed => _feed;

    /// <summary>Prepara los mensajes web. <paramref name="lookup"/> resuelve el regalo de una meta contra el catálogo.</summary>
    public void AttachFeed(Func<string, OverlayGiftRef?> lookup) => _feed = new OverlayFeed(Web, lookup);

    /// <summary>(Re)arranca el servidor según las preferencias. False si el puerto está ocupado.</summary>
    public bool StartWeb(UiPreferences prefs)
    {
        Web.Stop();
        if (!prefs.WebOverlayEnabled)
        {
            return true;
        }

        return Web.Start(prefs.ResolveWebOverlayPort(), prefs.WebOverlayLan, prefs.WebOverlayLan ? prefs.EnsureWebOverlayToken() : null);
    }

    /// <summary>Publica todo el estado a las páginas abiertas (al arrancar y al cambiar de perfil).</summary>
    public void PublishWeb(UiPreferences prefs, DeathCounter counter, IEnumerable<EditableGift> gifts, IEnumerable<GoalSnapshot> goals)
    {
        if (_feed == null)
        {
            return;
        }

        _feed.SetLook(OverlayLook.ToData(prefs));
        _feed.SetCounter(prefs.ResolveOverlayTitle(), counter.Value, IsLives(counter));
        _feed.SetCounterDesign(prefs.ResolveCounterDesign());
        _feed.SetGoalDesign(prefs.ResolveGoalDesign());
        _feed.SetAlertDesign(prefs.ResolveAlertDesign());
        _feed.SetBoard(prefs.ResolveGiftBoard());
        _feed.SetGifts(gifts);
        _feed.SetGoals(goals);
        _feed.SetTwitchAlertDesign(prefs.ResolveTwitchAlertDesign());
        _feed.SetTwitchBoardDesign(prefs.ResolveTwitchBoardDesign());
        _feed.SetTwitchTally(prefs.ResolveTwitchTally());
        _feed.SetTwitchMenu(TwitchMenu());
    }

    public async Task CopyAsync(string text)
    {
        if (Owner is { } window && TopLevel.GetTopLevel(window)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
        }
    }

    /// <summary>Resuelve la clave de un regalo de meta (id o nombre) contra el catálogo.</summary>
    public Func<string, GoalGiftInfo?>? GiftLookup { get; set; }

    public event Action? CounterClosedByUser;
    public event Action? GiftsClosedByUser;
    public event Action? GoalsClosedByUser;

    public void ShowCounter(DeathCounter counter, string title, UiPreferences prefs)
    {
        if (_counter == null)
        {
            _counter = new CounterOverlayWindow();
            _counter.Closed += (_, _) =>
            {
                if (_counter != null)
                {
                    prefs.OverlayLeft = _counter.Position.X;
                    prefs.OverlayTop = _counter.Position.Y;
                    prefs.Save();
                }

                _counter = null;
                if (!_suppressClose)
                {
                    CounterClosedByUser?.Invoke();
                }
            };
        }

        Place(_counter, prefs.OverlayLeft, prefs.OverlayTop);
        _counter.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _counter.Apply(counter, title);
        _counter.Show();
    }

    public void HideCounter(UiPreferences prefs)
    {
        if (_counter == null)
        {
            return;
        }

        prefs.OverlayLeft = _counter.Position.X;
        prefs.OverlayTop = _counter.Position.Y;
        prefs.Save();
        _suppressClose = true;
        _counter.Close();
        _suppressClose = false;
        _counter = null;
    }

    public void RefreshCounter(DeathCounter counter, string title, UiPreferences? prefs = null)
    {
        _feed?.SetCounter(title, counter.Value, IsLives(counter));
        if (_counter == null)
        {
            return;
        }

        if (prefs != null)
        {
            _counter.ApplyLook(prefs, prefs.ResolveOverlayScale());
        }

        _counter.Apply(counter, title);
    }

    public void RefreshCounterScale(UiPreferences prefs) =>
        _counter?.ApplyLook(prefs, prefs.ResolveOverlayScale());

    /// <summary>La lista de regalos cambió (edición, perfil nuevo…): la vista previa del panel se redibuja.</summary>
    public event Action? GiftsChanged;

    public void RefreshGifts(IEnumerable<EditableGift> gifts, UiPreferences? prefs = null)
    {
        _feed?.SetGifts(gifts);
        GiftsChanged?.Invoke();
        if (_gifts == null)
        {
            return;
        }

        if (prefs != null)
        {
            _gifts.ApplyLook(prefs, prefs.ResolveOverlayScale(), gifts);
        }
        else
        {
            _gifts.Apply(gifts);
        }
    }

    public void ShowGifts(IEnumerable<EditableGift> gifts, UiPreferences prefs)
    {
        if (_gifts == null)
        {
            _gifts = new GiftAlertOverlayWindow();
            _gifts.Closed += (_, _) =>
            {
                if (_gifts != null)
                {
                    prefs.GiftOverlayLeft = _gifts.Position.X;
                    prefs.GiftOverlayTop = _gifts.Position.Y;
                    prefs.Save();
                }

                _gifts = null;
                if (!_suppressClose)
                {
                    GiftsClosedByUser?.Invoke();
                }
            };
        }

        Place(_gifts, prefs.GiftOverlayLeft, prefs.GiftOverlayTop);
        _gifts.ApplyLook(prefs, prefs.ResolveOverlayScale(), gifts);
        _gifts.Show();
    }

    public void HideGifts(UiPreferences prefs)
    {
        if (_gifts == null)
        {
            return;
        }

        prefs.GiftOverlayLeft = _gifts.Position.X;
        prefs.GiftOverlayTop = _gifts.Position.Y;
        prefs.Save();
        _suppressClose = true;
        _gifts.Close();
        _suppressClose = false;
        _gifts = null;
    }

    /// <summary>Cambió la distribución o las animaciones del panel de regalos: web y ventana a la vez.</summary>
    public void RefreshGiftBoard(UiPreferences prefs, IEnumerable<EditableGift> gifts)
    {
        _feed?.SetBoard(prefs.ResolveGiftBoard());
        _gifts?.ApplyLook(prefs, prefs.ResolveOverlayScale(), gifts);
    }

    public void RefreshGiftsScale(UiPreferences prefs) =>
        _gifts?.ApplyLook(prefs, prefs.ResolveOverlayScale());

    public void RefreshOverlayScale(UiPreferences prefs)
    {
        _feed?.SetLook(OverlayLook.ToData(prefs));
        RefreshCounterScale(prefs);
        RefreshGiftsScale(prefs);
        RefreshGoalsScale(prefs);
        _alerts?.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _twitchAlerts?.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _twitchBoard?.ApplyLook(prefs, prefs.ResolveOverlayScale());
    }

    public void RefreshLook(UiPreferences prefs, DeathCounter counter, IEnumerable<EditableGift> gifts)
    {
        _feed?.SetLook(OverlayLook.ToData(prefs));
        _feed?.SetCounter(prefs.ResolveOverlayTitle(), counter.Value, IsLives(counter));
        _feed?.SetGifts(gifts);
        _counter?.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _counter?.Apply(counter, prefs.ResolveOverlayTitle());
        _gifts?.ApplyLook(prefs, prefs.ResolveOverlayScale(), gifts);
        _goals?.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _alerts?.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _twitchAlerts?.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _twitchBoard?.ApplyLook(prefs, prefs.ResolveOverlayScale());
    }

    private static bool IsLives(DeathCounter counter) => counter.Mode == DeathCounterMode.Lives;

    /// <summary>Cambió el diseño del contador, las metas, las alertas o los de Twitch: web y ventanas a la vez.</summary>
    public void RefreshDesigns(UiPreferences prefs)
    {
        _feed?.SetCounterDesign(prefs.ResolveCounterDesign());
        _feed?.SetGoalDesign(prefs.ResolveGoalDesign());
        _feed?.SetAlertDesign(prefs.ResolveAlertDesign());
        _feed?.SetTwitchAlertDesign(prefs.ResolveTwitchAlertDesign());
        _feed?.SetTwitchBoardDesign(prefs.ResolveTwitchBoardDesign());
        _counter?.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _goals?.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _alerts?.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _twitchAlerts?.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _twitchBoard?.ApplyLook(prefs, prefs.ResolveOverlayScale());
    }

    // ------------------------------------------------------------------ Twitch

    public event Action? TwitchAlertsClosedByUser;
    public event Action? TwitchBoardClosedByUser;

    /// <summary>Cambiaron los bits o los canjes del panel de Twitch: la vista previa se redibuja.</summary>
    public event Action? TwitchTallyChanged;

    public void ShowTwitchAlerts(UiPreferences prefs)
    {
        if (_twitchAlerts == null)
        {
            _twitchAlerts = new TwitchAlertOverlayWindow();
            _twitchAlerts.Closed += (_, _) =>
            {
                if (_twitchAlerts != null)
                {
                    prefs.TwitchAlertOverlayLeft = _twitchAlerts.Position.X;
                    prefs.TwitchAlertOverlayTop = _twitchAlerts.Position.Y;
                    prefs.Save();
                }

                _twitchAlerts = null;
                if (!_suppressClose)
                {
                    TwitchAlertsClosedByUser?.Invoke();
                }
            };
        }

        Place(_twitchAlerts, prefs.TwitchAlertOverlayLeft, prefs.TwitchAlertOverlayTop);
        _twitchAlerts.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _twitchAlerts.Show();
    }

    public void HideTwitchAlerts(UiPreferences prefs)
    {
        if (_twitchAlerts == null)
        {
            return;
        }

        prefs.TwitchAlertOverlayLeft = _twitchAlerts.Position.X;
        prefs.TwitchAlertOverlayTop = _twitchAlerts.Position.Y;
        prefs.Save();
        _suppressClose = true;
        _twitchAlerts.Close();
        _suppressClose = false;
        _twitchAlerts = null;
    }

    public void ShowTwitchBoard(UiPreferences prefs)
    {
        if (_twitchBoard == null)
        {
            _twitchBoard = new TwitchBoardOverlayWindow();
            _twitchBoard.Closed += (_, _) =>
            {
                if (_twitchBoard != null)
                {
                    prefs.TwitchBoardOverlayLeft = _twitchBoard.Position.X;
                    prefs.TwitchBoardOverlayTop = _twitchBoard.Position.Y;
                    prefs.Save();
                }

                _twitchBoard = null;
                if (!_suppressClose)
                {
                    TwitchBoardClosedByUser?.Invoke();
                }
            };
        }

        Place(_twitchBoard, prefs.TwitchBoardOverlayLeft, prefs.TwitchBoardOverlayTop);
        _twitchBoard.ApplyMenu(TwitchMenu());
        _twitchBoard.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _twitchBoard.Apply(prefs.ResolveTwitchTally());
        _twitchBoard.Show();
    }

    public void HideTwitchBoard(UiPreferences prefs)
    {
        if (_twitchBoard == null)
        {
            return;
        }

        prefs.TwitchBoardOverlayLeft = _twitchBoard.Position.X;
        prefs.TwitchBoardOverlayTop = _twitchBoard.Position.Y;
        prefs.Save();
        _suppressClose = true;
        _twitchBoard.Close();
        _suppressClose = false;
        _twitchBoard = null;
    }

    /// <summary>Alerta de Twitch (bits o canje): a las páginas web y a la ventana si está abierta.</summary>
    public void PushTwitch(string kind, string user, int amount, string title, string message, string effect = "")
    {
        _feed?.TwitchAlert(kind, user, amount, title, message, effect);
        _twitchAlerts?.Push(TwitchAlertRequest.Create(kind, user, amount, title, message, effect));
        _twitchBoard?.Flash(new TwitchMenuHit(kind, amount, title, Guid.NewGuid()));
    }

    /// <summary>De dónde sale la tabla de efectos de Twitch (las reglas del perfil activo).</summary>
    public Func<IReadOnlyList<TwitchMenuItem>>? TwitchMenuSource { get; set; }

    /// <summary>La tabla de efectos actual (vacía si no hay reglas).</summary>
    public IReadOnlyList<TwitchMenuItem> TwitchMenu() => TwitchMenuSource?.Invoke() ?? [];

    /// <summary>Cambiaron las reglas de Twitch: la tabla de efectos se publica (web, ventana y vista previa).</summary>
    public event Action? TwitchMenuChanged;

    public void RefreshTwitchMenu()
    {
        var menu = TwitchMenu();
        _feed?.SetTwitchMenu(menu);
        _twitchBoard?.ApplyMenu(menu);
        TwitchMenuChanged?.Invoke();
    }

    /// <summary>Publica los bits y canjes del panel de Twitch (web, ventana y vista previa).</summary>
    public void RefreshTwitchTally(TwitchTally tally)
    {
        _feed?.SetTwitchTally(tally);
        _twitchBoard?.Apply(tally);
        TwitchTallyChanged?.Invoke();
    }

    public event Action? AlertsClosedByUser;

    public void ShowAlerts(UiPreferences prefs)
    {
        if (_alerts == null)
        {
            _alerts = new AlertOverlayWindow();
            _alerts.Closed += (_, _) =>
            {
                if (_alerts != null)
                {
                    prefs.AlertOverlayLeft = _alerts.Position.X;
                    prefs.AlertOverlayTop = _alerts.Position.Y;
                    prefs.Save();
                }

                _alerts = null;
                if (!_suppressClose)
                {
                    AlertsClosedByUser?.Invoke();
                }
            };
        }

        Place(_alerts, prefs.AlertOverlayLeft, prefs.AlertOverlayTop);
        _alerts.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _alerts.Show();
    }

    public void HideAlerts(UiPreferences prefs)
    {
        if (_alerts == null)
        {
            return;
        }

        prefs.AlertOverlayLeft = _alerts.Position.X;
        prefs.AlertOverlayTop = _alerts.Position.Y;
        prefs.Save();
        _suppressClose = true;
        _alerts.Close();
        _suppressClose = false;
        _alerts = null;
    }

    /// <summary>Una alerta nueva (regalo, seguidor…): a las páginas web y a la ventana si está abierta.</summary>
    public void PushAlert(string kind, string user, string title, int count, string? imagePath, int? diamonds)
    {
        _feed?.Alert(kind, user, title, count, imagePath, diamonds);
        _alerts?.Push(AlertRequest.Create(kind, user, title, count, imagePath, diamonds));
    }

    public void ShowGoals(IEnumerable<GoalSnapshot> goals, UiPreferences prefs)
    {
        if (_goals == null)
        {
            _goals = new GoalOverlayWindow { GiftLookup = key => GiftLookup?.Invoke(key) };
            _goals.Closed += (_, _) =>
            {
                if (_goals != null)
                {
                    prefs.GoalOverlayLeft = _goals.Position.X;
                    prefs.GoalOverlayTop = _goals.Position.Y;
                    prefs.Save();
                }

                _goals = null;
                if (!_suppressClose)
                {
                    GoalsClosedByUser?.Invoke();
                }
            };
        }

        Place(_goals, prefs.GoalOverlayLeft, prefs.GoalOverlayTop);
        _goals.ApplyLook(prefs, prefs.ResolveOverlayScale());
        _goals.Apply(goals);
        _goals.Show();
    }

    public void HideGoals(UiPreferences prefs)
    {
        if (_goals == null)
        {
            return;
        }

        prefs.GoalOverlayLeft = _goals.Position.X;
        prefs.GoalOverlayTop = _goals.Position.Y;
        prefs.Save();
        _suppressClose = true;
        _goals.Close();
        _suppressClose = false;
        _goals = null;
    }

    /// <summary>Las metas cambiaron (progreso o edición): la vista previa de metas se redibuja.</summary>
    public event Action? GoalsChanged;

    public void RefreshGoals(IEnumerable<GoalSnapshot> goals, UiPreferences? prefs = null)
    {
        _feed?.SetGoals(goals);
        GoalsChanged?.Invoke();
        if (_goals == null)
        {
            return;
        }

        if (prefs != null)
        {
            _goals.ApplyLook(prefs, prefs.ResolveOverlayScale());
        }

        _goals.Apply(goals);
    }

    public void RefreshGoalsScale(UiPreferences prefs) =>
        _goals?.ApplyLook(prefs, prefs.ResolveOverlayScale());

    public void HighlightGift(string name, string? id)
    {
        _feed?.Highlight(name, id);
        _gifts?.Highlight(name, id);
    }

    public void CloseAll(UiPreferences prefs)
    {
        Web.Stop();
        _suppressClose = true;
        HideCounter(prefs);
        HideGifts(prefs);
        HideGoals(prefs);
        HideAlerts(prefs);
        HideTwitchAlerts(prefs);
        HideTwitchBoard(prefs);
        _suppressClose = false;
    }

    private static void Place(Window window, double left, double top)
    {
        if (double.IsNaN(left) || double.IsNaN(top))
        {
            return;
        }

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Position = new PixelPoint((int)left, (int)top);
    }
}
