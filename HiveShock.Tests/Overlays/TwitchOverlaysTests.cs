using System.Text.Json;
using HiveShock.Configuration;
using HiveShock.Hosting;
using HiveShock.Live;
using HiveShock.Networking;
using HiveShock.Overlays;

namespace HiveShock.Tests.Overlays;

public sealed class TwitchOverlaysTests
{
    [Theory]
    [InlineData(1, "#979797")]
    [InlineData(99, "#979797")]
    [InlineData(100, "#9C3EE8")]
    [InlineData(999, "#9C3EE8")]
    [InlineData(1000, "#1DB2A5")]
    [InlineData(5000, "#0099FE")]
    [InlineData(10000, "#F43021")]
    [InlineData(250000, "#F43021")]
    [InlineData(0, "#979797")]
    public void Bits_take_the_color_of_their_gem(int bits, string color) =>
        Assert.Equal(color, BitsTier.For(bits).Color);

    [Fact]
    public void Alert_design_falls_back_to_safe_values()
    {
        var d = new TwitchAlertDesign
        {
            Position = "lado", Style = "otro", Enter = "", DurationSeconds = -1, IconSize = 9999, MinBits = -5,
            BitsText = "  ", RedeemText = "", BitsColor = "rojo", RedeemColor = "#abcdef", Volume = double.NaN,
            Opacity = 0, BackgroundOpacity = -1,
        }.Normalized();

        Assert.Equal(AlertDesign.PositionTop, d.Position);
        Assert.Equal(AlertDesign.StyleBanner, d.Style);
        Assert.Equal(AlertDesign.EnterPop, d.Enter);
        Assert.Equal(6, d.DurationSeconds);
        Assert.Equal(220, d.IconSize);
        Assert.Equal(0, d.MinBits);
        Assert.Equal(TwitchAlertDesign.DefaultBitsText, d.BitsText);
        Assert.Equal(TwitchAlertDesign.DefaultRedeemText, d.RedeemText);
        Assert.Equal("", d.BitsColor);
        Assert.Equal("#ABCDEF", d.RedeemColor);
        Assert.Equal(0.5, d.Volume);
        Assert.Equal(1, d.Opacity);
        Assert.Equal(0, d.BackgroundOpacity);
    }

    [Fact]
    public void Alert_filters_by_kind_minimum_bits_and_minimum_cost()
    {
        var d = new TwitchAlertDesign { MinBits = 100, MinCost = 500 }.Normalized();

        Assert.False(d.Accepts(TwitchOverlayKinds.Bits, 99));
        Assert.True(d.Accepts(TwitchOverlayKinds.Bits, 100));
        Assert.False(d.Accepts(TwitchOverlayKinds.Redeem, 499));
        Assert.True(d.Accepts(TwitchOverlayKinds.Redeem, 500));
        Assert.False(d.Accepts("gift", 1000));

        var noBits = d with { ShowBits = false };
        Assert.False(noBits.Accepts(TwitchOverlayKinds.Bits, 5000));
        Assert.True(noBits.Accepts(TwitchOverlayKinds.Redeem, 500));
    }

    [Fact]
    public void Only_big_cheers_celebrate()
    {
        var d = new TwitchAlertDesign { BigBits = 1000 }.Normalized();

        Assert.True(d.IsBig(TwitchOverlayKinds.Bits, 1000));
        Assert.False(d.IsBig(TwitchOverlayKinds.Bits, 999));
        Assert.False(d.IsBig(TwitchOverlayKinds.Redeem, 100_000));
        Assert.False((d with { BigBits = 0 }).IsBig(TwitchOverlayKinds.Bits, 100_000));
        Assert.Equal(TimeSpan.FromSeconds(9), d.Duration(big: true));
    }

    [Fact]
    public void Texts_fill_bits_reward_and_cost()
    {
        var d = new TwitchAlertDesign { BitsText = "¡{bits} bits!", RedeemText = "canjeó {reward} por {cost}" }.Normalized();

        Assert.Equal("¡1,500 bits!", d.Line(TwitchOverlayKinds.Bits, 1500, ""));
        Assert.Equal("canjeó Hidratarse por 300", d.Line(TwitchOverlayKinds.Redeem, 300, " Hidratarse "));
        Assert.Equal("canjeó una recompensa por 0", d.Line(TwitchOverlayKinds.Redeem, 0, ""));
        Assert.True(d.CostInText);
        Assert.False(TwitchAlertDesign.Default.CostInText);
    }

    [Fact]
    public void Accent_follows_the_gem_or_the_chosen_colors()
    {
        var d = TwitchAlertDesign.Default;
        Assert.Equal("#1DB2A5", d.AccentFor(TwitchOverlayKinds.Bits, 1200));
        Assert.Equal(TwitchAlertDesign.TwitchPurple, d.AccentFor(TwitchOverlayKinds.Redeem, 100));

        var custom = new TwitchAlertDesign { TierColors = false, BitsColor = "#FF4F9A", RedeemColor = "#25D9F5" }.Normalized();
        Assert.Equal("#FF4F9A", custom.AccentFor(TwitchOverlayKinds.Bits, 1200));
        Assert.Equal("#25D9F5", custom.AccentFor(TwitchOverlayKinds.Redeem, 100));
    }

    [Theory]
    [InlineData("Cheer100 hola Kappa50 qué tal", "hola qué tal")]
    [InlineData("cheer1", "")]
    [InlineData("¡gracias por 100 años!", "¡gracias por 100 años!")]
    [InlineData(null, "")]
    public void Cheermotes_are_removed_from_the_message(string? message, string expected) =>
        Assert.Equal(expected, TwitchAlertDesign.CleanMessage(message));

    [Fact]
    public void Long_cheer_messages_are_trimmed()
    {
        var text = TwitchAlertDesign.CleanMessage(new string('a', 300));
        Assert.Equal(141, text.Length);
        Assert.EndsWith("…", text);
    }

    [Fact]
    public void Board_goal_shows_progress_and_can_count_past_the_target()
    {
        var d = new TwitchBoardDesign { GoalTarget = 1000 }.Normalized();

        Assert.Equal("640 / 1,000", d.Progress(640));
        Assert.Equal(64, d.Percent(640));
        Assert.Equal("1,200 / 1,000", d.Progress(1200));
        Assert.Equal(120, d.Percent(1200));
        Assert.Equal(1, d.Fraction(1200));

        var capped = d with { GoalOverflow = false };
        Assert.Equal("1,000 / 1,000", capped.Progress(1200));
        Assert.Equal(100, capped.Percent(1200));

        Assert.True(d.JustCompleted(900, 1000));
        Assert.False(d.JustCompleted(1000, 1100));
        Assert.False(d.JustCompleted(100, 999));
    }

    [Fact]
    public void Board_design_is_clamped_and_uses_twitch_purple_by_default()
    {
        var d = new TwitchBoardDesign
        {
            Layout = "diagonal", GoalTarget = 0, TopCount = 50, RedeemCount = 0, GoalTitle = "", Celebrate = "fuegos",
        }.Normalized();

        Assert.Equal(TwitchBoardDesign.LayoutColumn, d.Layout);
        Assert.Equal(1, d.GoalTarget);
        Assert.Equal(10, d.TopCount);
        Assert.Equal(1, d.RedeemCount);
        Assert.Equal(TwitchBoardDesign.DefaultGoalTitle, d.GoalTitle);
        Assert.Equal(GoalDesign.CelebrateConfetti, d.Celebrate);
        Assert.Equal(TwitchAlertDesign.TwitchPurple, d.Accent);
        Assert.Equal(TwitchAlertDesign.TwitchPurple, d.BarColor(5000));
        Assert.Equal("#0099FE", (d with { TierColors = true }).BarColor(5000));
    }

    [Fact]
    public void Tally_adds_up_bits_per_viewer_and_keeps_the_top_sorted()
    {
        var t = TwitchTally.Empty
            .AddCheer("Ana", 100)
            .AddCheer("Beto", 300)
            .AddCheer("ana", 250)
            .AddCheer("", 5)
            .AddCheer("Beto", 0);

        Assert.Equal(655, t.BitsTotal);
        Assert.Equal(["Ana", "Beto", "Anónimo"], t.Top(5).Select(c => c.User));
        Assert.Equal(350, t.Top(1)[0].Bits);
        Assert.Equal("Anónimo", t.LastCheerUser);
        Assert.Equal(5, t.LastCheerBits);
    }

    [Fact]
    public void Tally_keeps_the_latest_redeems_first_and_caps_them()
    {
        var t = TwitchTally.Empty;
        var at = DateTimeOffset.UnixEpoch;
        for (var i = 0; i < 15; i++)
        {
            t = t.AddRedeem("u" + i, "Premio " + i, i * 10, at.AddMinutes(i));
        }

        Assert.Equal(TwitchTally.MaxRedeems, t.Redeems.Count);
        Assert.Equal("u14", t.Recent(1)[0].User);
        Assert.Equal(["u14", "u13", "u12"], t.Recent(3).Select(r => r.User));
    }

    [Fact]
    public void Tally_survives_a_json_round_trip_and_repairs_bad_values()
    {
        var t = TwitchTally.Empty.AddCheer("Ana", 100).AddRedeem("Beto", "Hidratarse", 50, DateTimeOffset.UnixEpoch);
        var back = JsonSerializer.Deserialize<TwitchTally>(JsonSerializer.Serialize(t))!.Normalized();

        Assert.Equal(100, back.BitsTotal);
        Assert.Equal("Ana", Assert.Single(back.Cheerers).User);
        Assert.Equal("Hidratarse", Assert.Single(back.Redeems).Reward);

        var broken = JsonSerializer.Deserialize<TwitchTally>("""{"BitsTotal":-4,"Cheerers":null,"Redeems":null,"LastCheerUser":null}""")!
            .Normalized();
        Assert.Equal(0, broken.BitsTotal);
        Assert.Empty(broken.Cheerers);
        Assert.Empty(broken.Redeems);
        Assert.Equal("", broken.LastCheerUser);
    }
}

/// <summary>Opacidad de los overlays: la del overlay entero y la propia del fondo.</summary>
public sealed class OverlayOpacityTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    [InlineData(double.NaN, 1)]
    [InlineData(0.02, 0.1)]
    [InlineData(0.6, 0.6)]
    [InlineData(4, 1)]
    public void Overlay_opacity_stays_between_10_and_100_percent(double given, double expected)
    {
        Assert.Equal(expected, new CounterDesign { Opacity = given }.Normalized().Opacity);
        Assert.Equal(expected, new GoalDesign { Opacity = given }.Normalized().Opacity);
        Assert.Equal(expected, new AlertDesign { Opacity = given }.Normalized().Opacity);
        Assert.Equal(expected, new GiftBoardSettings { Opacity = given }.Normalized().Opacity);
        Assert.Equal(expected, new TwitchBoardDesign { Opacity = given }.Normalized().Opacity);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(0.01, 0.05)]
    [InlineData(0.4, 0.4)]
    [InlineData(3, 1)]
    public void Own_background_opacity_is_zero_for_the_general_one_or_clamped(double given, double expected) =>
        Assert.Equal(expected, new GoalDesign { BackgroundOpacity = given }.Normalized().BackgroundOpacity);

    [Fact]
    public void Background_uses_the_own_value_or_the_general_one()
    {
        Assert.Equal(0.9, OverlayOpacity.Background(0, 0.9));
        Assert.Equal(0.3, OverlayOpacity.Background(0.3, 0.9));
    }

    [Fact]
    public void Alerts_keep_a_readable_background_unless_one_is_chosen()
    {
        Assert.Equal(0.85, AlertDesign.Default.ResolveBackground(0.4));
        Assert.Equal(0.94, AlertDesign.Default.ResolveBackground(0.94));
        Assert.Equal(0.3, new AlertDesign { BackgroundOpacity = 0.3 }.Normalized().ResolveBackground(0.94));
        Assert.Equal(0.2, new TwitchAlertDesign { BackgroundOpacity = 0.2 }.Normalized().ResolveBackground(0.94));
    }

    [Fact]
    public void Old_preferences_without_opacity_stay_fully_opaque()
    {
        var d = JsonSerializer.Deserialize<CounterDesign>("""{"Style":"badge"}""")!.Normalized();
        Assert.Equal(1, d.Opacity);
        Assert.Equal(0, d.BackgroundOpacity);
    }
}

/// <summary>El router avisa a los overlays de Twitch de cada cheer y canje, tenga o no efecto.</summary>
public sealed class TwitchOverlayRouterTests : IDisposable
{
    private const string GiftsJson = """
        { "gifts": [], "twitch": { "bits": [ { "min": 1000, "effect": "impulse" } ],
          "rewards": [ { "rewardId": "rw9", "title": "Soltar zombi", "effect": "impulse" } ] } }
        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "hiveshock-twov-" + Guid.NewGuid().ToString("N"));
    private readonly CancellationTokenSource _cts = new();
    private readonly ViewerGuard _guard = new(() => null, _ => { });
    private readonly OverlayNotifier _overlay = new();
    private readonly List<OverlayTwitchEventArgs> _events = [];
    private readonly EffectDispatcher _dispatcher;
    private readonly LiveEffectRouter _router;

    public TwitchOverlayRouterTests()
    {
        Directory.CreateDirectory(_dir);
        var giftsPath = Path.Combine(_dir, "gifts.json");
        File.WriteAllText(giftsPath, GiftsJson);
        var impulse = JsonDocument.Parse("""{ "action": "impulse" }""").RootElement
            .EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
        var effects = new EffectCatalog(new Dictionary<string, Dictionary<string, JsonElement>> { ["impulse"] = impulse });
        var gifts = new GiftConfigStore(effects);
        gifts.Reload(giftsPath);
        var options = new BridgeOptions { DryRun = true, EffectGapMs = 0, TwitchUserLogin = "streamer" };
        _dispatcher = new EffectDispatcher(effects, new GameTcpClient(options), _guard);
        _router = new LiveEffectRouter(
            options, effects, gifts, new GiftCatalogStore(Path.Combine(_dir, "catalog.json")), _dispatcher, _overlay,
            new GiftGoalBank(), _guard);
        _overlay.TwitchRaised += (_, e) => _events.Add(e);
    }

    public void Dispose()
    {
        _cts.Cancel();
        _router.Dispose();
        _dispatcher.Dispose();
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch
        {
            // el directorio temporal no importa
        }
    }

    private static ViewerIdentity Tw(string id, string login) => new(LivePortIds.Twitch, id, login, login);

    [Fact]
    public void A_cheer_without_an_effect_still_reaches_the_overlay_with_its_message()
    {
        _router.HandleCheer(Tw("1", "ana"), 50, _cts.Token, "Cheer50 hola");

        var e = Assert.Single(_events);
        Assert.Equal(TwitchOverlayKinds.Bits, e.Kind);
        Assert.Equal(50, e.Amount);
        Assert.Equal("Cheer50 hola", e.Message);
        Assert.Contains("ana", e.User, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Any_redemption_reaches_the_overlay_with_reward_cost_and_input()
    {
        _router.HandleTwitchRedemption(Tw("2", "beto"), new TwitchRedemption("r1", "rw1", "Hidratarse", 300, "¡agua!"), _cts.Token);

        var e = Assert.Single(_events);
        Assert.Equal(TwitchOverlayKinds.Redeem, e.Kind);
        Assert.Equal(300, e.Amount);
        Assert.Equal("Hidratarse", e.Title);
        Assert.Equal("¡agua!", e.Message);
    }

    [Fact]
    public void Blocked_viewers_get_no_overlay()
    {
        _guard.Block(Tw("3", "malo"));

        _router.HandleCheer(Tw("3", "malo"), 5000, _cts.Token);
        _router.HandleTwitchRedemption(Tw("3", "malo"), new TwitchRedemption("r2", "rw1", "Premio", 100, ""), _cts.Token);

        Assert.Empty(_events);
    }

    [Fact]
    public void The_alert_says_which_effect_the_cheer_launches()
    {
        _router.HandleCheer(Tw("4", "caro"), 1500, _cts.Token);
        _router.HandleCheer(Tw("5", "dani"), 10, _cts.Token);

        Assert.Equal(2, _events.Count);
        Assert.False(string.IsNullOrWhiteSpace(_events[0].Effect));
        Assert.Equal("", _events[1].Effect);
    }

    [Fact]
    public void The_alert_says_which_effect_the_redemption_launches()
    {
        _router.HandleTwitchRedemption(Tw("6", "eva"), new TwitchRedemption("r3", "rw9", "Soltar zombi", 800, ""), _cts.Token);
        _router.HandleTwitchRedemption(Tw("7", "fer"), new TwitchRedemption("r4", "otra", "Hidratarse", 100, ""), _cts.Token);

        Assert.Equal(2, _events.Count);
        Assert.False(string.IsNullOrWhiteSpace(_events[0].Effect));
        Assert.Equal("", _events[1].Effect);
    }
}

public sealed class TwitchEffectMenuTests
{
    private static readonly IReadOnlyList<TwitchMenuItem> Menu =
    [
        new(TwitchOverlayKinds.Bits, 100, "", "Curar"),
        new(TwitchOverlayKinds.Bits, 500, "", "Zombi"),
        new(TwitchOverlayKinds.Bits, 1000, "", "Lluvia"),
        new(TwitchOverlayKinds.Redeem, 0, "Hidratarse", "Curar"),
    ];

    [Theory]
    [InlineData(50, null)]
    [InlineData(100, 100)]
    [InlineData(999, 500)]
    [InlineData(25000, 1000)]
    public void Bits_light_up_the_highest_bracket_reached(int bits, int? expected) =>
        Assert.Equal(expected, TwitchEffectMenu.Match(Menu, TwitchOverlayKinds.Bits, bits, null)?.Amount);

    [Fact]
    public void Redemptions_match_their_reward_by_name_ignoring_case()
    {
        Assert.Equal("Curar", TwitchEffectMenu.Match(Menu, TwitchOverlayKinds.Redeem, 300, " hidratarse ")?.Effect);
        Assert.Null(TwitchEffectMenu.Match(Menu, TwitchOverlayKinds.Redeem, 300, "Otra"));
    }

    [Fact]
    public void Rows_that_do_not_fit_rotate_in_pages()
    {
        var d = new TwitchBoardDesign { MenuCount = 3 }.Normalized();
        var all = TwitchEffectMenu.Filtered(Menu, d);

        Assert.Equal(2, TwitchEffectMenu.PageCount(all.Count, d));
        Assert.Equal([100, 500, 1000], TwitchEffectMenu.Page(all, d, 0).Select(i => i.Amount));
        Assert.Equal(["Hidratarse"], TwitchEffectMenu.Page(all, d, 1).Select(i => i.Title));
        Assert.Equal(TwitchEffectMenu.Page(all, d, 0), TwitchEffectMenu.Page(all, d, 2));
        Assert.Equal(1, TwitchEffectMenu.PageOf(all, d, Menu[3]));
    }

    [Fact]
    public void Without_rotation_only_the_first_rows_are_shown()
    {
        var d = new TwitchBoardDesign { MenuCount = 3, MenuRotate = false }.Normalized();
        var all = TwitchEffectMenu.Filtered(Menu, d);

        Assert.Equal(1, TwitchEffectMenu.PageCount(all.Count, d));
        Assert.Equal(TwitchEffectMenu.Page(all, d, 0), TwitchEffectMenu.Page(all, d, 1));
        Assert.Equal(3, TwitchEffectMenu.Visible(Menu, d).Count);
    }

    [Fact]
    public void Board_sizes_and_timings_stay_in_range()
    {
        var d = new TwitchBoardDesign
        {
            MenuRotateSeconds = 0.5, MenuTransition = "spin", MenuTransitionMs = 99999,
            TitleSize = 3, TextSize = 0, NumberSize = 500, TitleColor = "rojo", TextColor = "#ff00aa",
            BlockWidth = 10, Gap = -4, CornerRadius = 0,
        }.Normalized();

        Assert.Equal(2, d.MenuRotateSeconds);
        Assert.Equal(GiftBoard.TransitionFade, d.MenuTransition);
        Assert.Equal(2000, d.MenuTransitionMs);
        Assert.Equal(10, d.TitleSize);
        Assert.Equal(0, d.TextSize);
        Assert.Equal(80, d.NumberSize);
        Assert.Equal("", d.TitleColor);
        Assert.Equal("#FF00AA", d.TextColor);
        Assert.Equal(160, d.BlockWidth);
        Assert.Equal(14, d.Gap);
        Assert.Equal(0, d.CornerRadius);
        Assert.Equal(14, d.ResolveTextSize(14));
        Assert.Equal(80, d.ResolveNumberSize(72));
        Assert.Equal(30.2, new TwitchBoardDesign().ResolveNumberSize(72));
    }

    [Fact]
    public void The_board_shows_only_the_chosen_kinds_and_rows()
    {
        var onlyBits = TwitchEffectMenu.Visible(Menu, new TwitchBoardDesign { MenuRewards = false, MenuCount = 2 }.Normalized());
        Assert.Equal([100, 500], onlyBits.Select(i => i.Amount));

        var onlyRewards = TwitchEffectMenu.Visible(Menu, new TwitchBoardDesign { MenuBits = false }.Normalized());
        Assert.Equal("Hidratarse", Assert.Single(onlyRewards).Title);
    }

    [Fact]
    public void The_effect_line_uses_the_text_and_hides_when_off_or_empty()
    {
        var d = new TwitchAlertDesign { EffectText = "lanza {effect}" }.Normalized();
        Assert.Equal("lanza Curar", d.EffectLine("Curar"));
        Assert.Equal("", d.EffectLine(""));
        Assert.Equal("", (d with { ShowEffect = false }).EffectLine("Curar"));
        Assert.Equal("Curar", new TwitchAlertDesign { EffectText = "  " }.Normalized().EffectLine("Curar"));
    }
}

public sealed class OverlayDesignPackageTests
{
    [Fact]
    public void A_package_round_trips_through_its_file()
    {
        var package = new OverlayDesignPackage
        {
            Look = new OverlayLookSettings { Scale = 2, BackgroundColor = "#112233", CounterTitle = "Caídas" },
            Alerts = new AlertDesign { Style = AlertDesign.StyleCard, BigDiamonds = 500 },
            TwitchBoard = new TwitchBoardDesign { GoalTarget = 4200, MenuTitle = "Qué hace", ShowTop = false },
        };

        Assert.True(OverlayDesignPackage.TryParse(package.ToJson(), out var back, out var error), error);
        Assert.Equal(2, back.Look.Scale);
        Assert.Equal("#112233", back.Look.BackgroundColor);
        Assert.Equal("Caídas", back.Look.ResolveCounterTitle(lives: true));
        Assert.Equal(AlertDesign.StyleCard, back.Alerts.Style);
        Assert.Equal(4200, back.TwitchBoard.GoalTarget);
        Assert.Equal("Qué hace", back.TwitchBoard.MenuTitle);
        Assert.False(back.TwitchBoard.ShowTop);
    }

    [Theory]
    [InlineData("")]
    [InlineData("no es json")]
    [InlineData("{ \"format\": \"otra-cosa\" }")]
    [InlineData("{ \"format\": \"hiveshock-overlays\", \"version\": 99 }")]
    public void Anything_else_is_rejected_with_a_reason(string json)
    {
        Assert.False(OverlayDesignPackage.TryParse(json, out _, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void Missing_or_broken_parts_fall_back_to_the_defaults()
    {
        const string json = """{ "format": "hiveshock-overlays", "look": { "scale": 99, "numberColor": "rojo" }, "counter": null }""";

        Assert.True(OverlayDesignPackage.TryParse(json, out var p, out _));
        Assert.Equal(3, p.Look.Scale);
        Assert.Equal("", p.Look.NumberColor);
        Assert.Equal(CounterDesign.Default.Normalized(), p.Counter);
        Assert.Equal("Vidas", p.Look.ResolveCounterTitle(lives: true));
        Assert.Equal("#F7F7F7", p.Look.ToData().NumberColor);
    }
}
