using System.Text.Json;
using HiveShock.Configuration;
using HiveShock.Live;
using HiveShock.Overlays;

namespace HiveShock.Tests.Overlays;

public sealed class OverlayDesignsTests
{
    private static GoalSnapshot Goal(string id, int count, int need, bool closed = false, bool repeat = true) =>
        new() { Id = id, Label = id, Count = count, Need = need, Closed = closed, Repeat = repeat };

    // ---------------------------------------------------------------- contador

    [Fact]
    public void Counter_icon_auto_follows_the_mode()
    {
        var d = CounterDesign.Default;
        Assert.Equal(CounterDesign.IconHeart, d.ResolveIcon(lives: true));
        Assert.Equal(CounterDesign.IconSkull, d.ResolveIcon(lives: false));
        Assert.Equal(CounterDesign.IconStar, (d with { Icon = CounterDesign.IconStar }).ResolveIcon(lives: true));
    }

    [Fact]
    public void Counter_warning_only_when_enabled_and_at_or_below_the_threshold()
    {
        Assert.False(CounterDesign.Default.IsWarning(0));
        var d = new CounterDesign { WarnAt = 3 };
        Assert.True(d.IsWarning(3));
        Assert.True(d.IsWarning(1));
        Assert.False(d.IsWarning(4));
    }

    [Fact]
    public void Counter_normalized_rejects_unknown_values()
    {
        var d = new CounterDesign { Style = "neon", Icon = "dragon", TitlePosition = "LEFT", ChangeAnimation = "ROLL", WarnAt = -5, AccentColor = "#abcdef" }.Normalized();
        Assert.Equal(CounterDesign.StyleCard, d.Style);
        Assert.Equal(CounterDesign.IconAuto, d.Icon);
        Assert.Equal(CounterDesign.TitleTop, d.TitlePosition);
        Assert.Equal(CounterDesign.ChangeRoll, d.ChangeAnimation);
        Assert.Equal(0, d.WarnAt);
        Assert.Equal("#ABCDEF", d.AccentColor);
    }

    // ---------------------------------------------------------------- metas

    [Fact]
    public void Goals_hide_completed_one_shot_goals_on_request()
    {
        var goals = new[] { Goal("a", 1, 3), Goal("b", 3, 3, closed: true, repeat: false), Goal("c", 0, 2, closed: true) };
        Assert.Equal(3, GoalDesign.Default.Visible(goals).Count);
        Assert.Equal(["a", "c"], new GoalDesign { HideCompleted = true }.Visible(goals).Select(g => g.Id));
    }

    [Fact]
    public void Goals_page_and_wrap_when_they_do_not_fit()
    {
        var d = new GoalDesign { MaxVisible = 2 };
        var items = Enumerable.Range(0, 5).ToList();
        Assert.True(d.Rotates(5));
        Assert.Equal(3, d.PageCount(5));
        Assert.Equal([4], d.Page(items, 2));
        Assert.Equal([0, 1], d.Page(items, 3));
        Assert.Equal([0, 1], (d with { Rotate = false }).Page(items, 1));
    }

    [Fact]
    public void Goal_fraction_counts_closed_one_shot_goals_as_full()
    {
        Assert.Equal(0.6, GoalDesign.Fraction(Goal("a", 3, 5)), 3);
        Assert.Equal(1, GoalDesign.Fraction(Goal("a", 0, 5, closed: true, repeat: false)));
        Assert.Equal(0, GoalDesign.Fraction(Goal("a", 3, 0)));
    }

    [Fact]
    public void Goal_completion_is_detected_by_reaching_closing_or_wrapping()
    {
        Assert.True(GoalDesign.JustCompleted(Goal("a", 4, 5), Goal("a", 5, 5)));
        Assert.True(GoalDesign.JustCompleted(Goal("a", 4, 5), Goal("a", 0, 5)));
        Assert.True(GoalDesign.JustCompleted(Goal("a", 4, 5, repeat: false), Goal("a", 5, 5, closed: true, repeat: false)));
        Assert.False(GoalDesign.JustCompleted(Goal("a", 2, 5), Goal("a", 3, 5)));
        Assert.False(GoalDesign.JustCompleted(Goal("a", 0, 5), Goal("a", 0, 5)));
        Assert.False(GoalDesign.JustCompleted(Goal("a", 4, 5), Goal("b", 5, 5)));
    }

    // ---------------------------------------------------------------- alertas

    [Fact]
    public void Alerts_filter_by_kind_and_minimum_value()
    {
        var d = new AlertDesign { MinDiamonds = 100 };
        Assert.True(d.Accepts("gift", 50, 2));
        Assert.False(d.Accepts("gift", 10, 5));
        Assert.True(d.Accepts("gift", null, 1)); // sin precio conocido, pasa
        Assert.True(d.Accepts("follow", null, 1));
        Assert.False((d with { ShowFollows = false }).Accepts("follow", null, 1));
        Assert.False((d with { ShowGifts = false }).Accepts("gift", 1000, 1));
    }

    [Fact]
    public void Big_alerts_last_longer()
    {
        var d = new AlertDesign { BigDiamonds = 1000, DurationSeconds = 6 };
        Assert.True(d.IsBig("gift", 500, 2));
        Assert.False(d.IsBig("gift", 500, 1));
        Assert.False(d.IsBig("follow", 5000, 1));
        Assert.False((d with { BigDiamonds = 0 }).IsBig("gift", 99999, 1));
        Assert.Equal(TimeSpan.FromSeconds(9), d.Duration(big: true));
    }

    [Fact]
    public void Alert_text_fills_the_placeholders()
    {
        var d = new AlertDesign { GiftText = "¡{count} × {GIFT}!" };
        Assert.Equal("¡3 × León!", d.Line("gift", "León", 3));
        Assert.True(d.CountInText);
        Assert.Equal("envió Rosa", AlertDesign.Default.Line("gift", "Rosa", 3));
        Assert.False(AlertDesign.Default.CountInText);
        Assert.Equal("ahora te sigue", AlertDesign.Default.Line("follow", "", 1));
    }

    [Fact]
    public void Alert_normalized_restores_empty_texts_and_clamps()
    {
        var d = new AlertDesign { GiftText = "  ", Position = "LEFT", DurationSeconds = 99, Volume = 0 }.Normalized();
        Assert.Equal(AlertDesign.DefaultGiftText, d.GiftText);
        Assert.Equal(AlertDesign.PositionTop, d.Position);
        Assert.Equal(30, d.DurationSeconds);
        Assert.Equal(0.5, d.Volume);
    }

    [Fact]
    public void Designs_survive_a_json_round_trip()
    {
        var counter = new CounterDesign { Style = CounterDesign.StyleBadge, WarnAt = 3 };
        var goals = new GoalDesign { Style = GoalDesign.StyleRing, Columns = 4 };
        var alerts = new AlertDesign { Position = AlertDesign.PositionBottom, GiftText = "regaló {gift}" };
        Assert.Equal(counter, JsonSerializer.Deserialize<CounterDesign>(JsonSerializer.Serialize(counter, UserDataStore.JsonOptions), UserDataStore.JsonOptions));
        Assert.Equal(goals, JsonSerializer.Deserialize<GoalDesign>(JsonSerializer.Serialize(goals, UserDataStore.JsonOptions), UserDataStore.JsonOptions));
        Assert.Equal(alerts, JsonSerializer.Deserialize<AlertDesign>(JsonSerializer.Serialize(alerts, UserDataStore.JsonOptions), UserDataStore.JsonOptions));
    }
}
