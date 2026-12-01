using HiveShock.Configuration;
using HiveShock.Mobile.ViewModels;

namespace HiveShock.Tests.Mobile;

/// <summary>Reglas de la app móvil que protegen la configuración del usuario (sin pantalla).</summary>
public sealed class MobileRulesTests
{
    [Fact]
    public void A_dropdown_sending_null_does_not_wipe_the_gift_effect()
    {
        var gift = new EditableGift { Gift = "Rose", Effect = "heal" };
        var row = new GiftMapRow(gift);
        var notified = false;
        row.PropertyChanged += (_, e) => notified |= e.PropertyName == nameof(GiftMapRow.Effect);

        row.Effect = null!;

        Assert.Equal("heal", row.Effect);
        Assert.Equal("heal", gift.Effect);
        Assert.True(notified); // se repinta el desplegable con el valor bueno
    }

    [Fact]
    public void Chat_bits_reward_and_goal_rows_also_ignore_null_effects()
    {
        var chat = new ChatMapRow { Effect = "jump" };
        var bits = new BitsMapRow { Effect = "jump" };
        var reward = new RewardMapRow { Effect = "jump" };
        var goal = new GoalMapRow { Effect = "jump" };

        chat.Effect = null!;
        bits.Effect = null!;
        reward.Effect = null!;
        goal.Effect = null!;

        Assert.All(new[] { chat.Effect, bits.Effect, reward.Effect, goal.Effect }, e => Assert.Equal("jump", e));
    }

    [Fact]
    public void Min_count_only_changes_with_a_valid_number()
    {
        var gift = new EditableGift { Gift = "Rose", MinCount = 3 };
        var row = new GiftMapRow(gift);

        row.MinCountText = "abc";
        Assert.True(row.MinCountInvalid);
        Assert.Equal(3, gift.MinCount);

        row.MinCountText = "0";
        Assert.True(row.MinCountInvalid);
        Assert.Equal(3, gift.MinCount);

        row.MinCountText = " 10 ";
        Assert.False(row.MinCountInvalid);
        Assert.Equal(10, gift.MinCount);
    }

    [Fact]
    public void Session_stats_add_up_and_rank_the_top_viewers()
    {
        var stats = new SessionStats();
        stats.AddGift("Ana", 3, 100);
        stats.AddGift("Luis", 1, 1000);
        stats.AddGift("Ana", 1, 50);
        stats.AddGift("Eva", 5, null); // sin precio: cuenta como regalo, no como diamantes
        stats.AddFollow();
        stats.AddEffect();

        Assert.Equal(10, stats.Gifts);
        Assert.Equal(1350, stats.Diamonds);
        Assert.Equal(1, stats.Follows);
        Assert.Equal(1, stats.Effects);
        Assert.Equal(["Luis", "Ana"], stats.Top.Select(t => t.Name));

        stats.Reset();
        Assert.Equal(0, stats.Gifts);
        Assert.Empty(stats.Top);
    }

    [Theory]
    [InlineData(999, "999")]
    [InlineData(1500, "1.5k")]
    [InlineData(25000, "25k")]
    [InlineData(2_500_000, "2.5M")]
    public void Large_numbers_are_compact(int value, string expected) =>
        Assert.Equal(expected, SessionStats.Compact(value).Replace(',', '.'));
}
