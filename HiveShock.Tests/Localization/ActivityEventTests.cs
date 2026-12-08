using System.Reflection;
using HiveShock.Localization;
using HiveShock.Logging;

namespace HiveShock.Tests.Localization;

/// <summary>
/// El panel de actividad traduce los <see cref="ActivityEvent"/> que acompañan al registro: cada tipo necesita su
/// texto <c>activity.&lt;tipo&gt;</c> en todos los idiomas, y no debe quedar ningún texto sin tipo que lo use.
/// </summary>
public sealed class ActivityEventTests
{
    private static List<string> Kinds() =>
        typeof(Activity).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f is { IsLiteral: true } && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();

    [Fact]
    public void Kinds_are_unique()
    {
        var kinds = Kinds();
        Assert.NotEmpty(kinds);
        Assert.Equal(kinds.Count, kinds.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [MemberData(nameof(LocalizationFilesTests.Codes), MemberType = typeof(LocalizationFilesTests))]
    public void Every_kind_has_text_and_every_activity_text_has_a_kind(string code)
    {
        var table = Loc.LoadTable(code);
        var expected = Kinds().Select(k => "activity." + k).Order(StringComparer.Ordinal).ToList();
        var actual = table.Keys.Where(k => k.StartsWith("activity.", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal).ToList();

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Text_key_is_the_kind_under_activity()
    {
        Assert.Equal("activity.gift", Activity.Of(Activity.Gift, "ana", "Rosa", 3, "jump").TextKey);
    }

    [Fact]
    public void Session_ready_only_for_connected_or_offline_modes()
    {
        Assert.True(Activity.Of(Activity.TikTokLive).MarksSessionReady);
        Assert.True(Activity.Of(Activity.TwitchLive).MarksSessionReady);
        Assert.True(Activity.Of(Activity.TestReady).MarksSessionReady);
        Assert.True(Activity.Of(Activity.CaptureStarted).MarksSessionReady);
        Assert.False(Activity.Of(Activity.TikTokConnecting).MarksSessionReady);
        Assert.False(Activity.Of(Activity.Gift, "ana", "Rosa", 1, "jump").MarksSessionReady);
    }

    [Theory]
    [InlineData(TwitchRewardsIssue.Setup, Activity.TwitchRewardsFailed)]
    [InlineData(TwitchRewardsIssue.Permission, Activity.TwitchRewardsRelogin)]
    [InlineData(TwitchRewardsIssue.Redemption, Activity.TwitchRedemptionFailed)]
    [InlineData(TwitchRewardsIssue.Toggle, Activity.TwitchRewardToggleFailed)]
    public void Twitch_rewards_problem_maps_to_its_kind(TwitchRewardsIssue issue, string kind)
    {
        Assert.Equal(kind, Activity.TwitchRewardsProblem(issue).Kind);
    }

    [Fact]
    public void Log_entry_carries_the_event_and_keeps_the_spanish_message()
    {
        var seen = new List<LogEntry>();
        var marker = "prueba-actividad-" + Guid.NewGuid().ToString("N");

        void OnLog(LogEntry e)
        {
            if (e.Message.Contains(marker, StringComparison.Ordinal))
            {
                lock (seen)
                {
                    seen.Add(e);
                }
            }
        }

        BridgeLog.Logged += OnLog;
        try
        {
            BridgeLog.Info($"Follow ana -> jump {marker}", Activity.Of(Activity.Follow, "ana", "jump"));
            BridgeLog.Info($"línea técnica {marker}");
        }
        finally
        {
            BridgeLog.Logged -= OnLog;
        }

        Assert.Equal(2, seen.Count);
        Assert.Equal(Activity.Follow, seen[0].Activity?.Kind);
        Assert.Equal(["ana", "jump"], seen[0].Activity!.Args);
        Assert.StartsWith("Follow ana -> jump", seen[0].Message, StringComparison.Ordinal);
        Assert.Null(seen[1].Activity);
    }
}
