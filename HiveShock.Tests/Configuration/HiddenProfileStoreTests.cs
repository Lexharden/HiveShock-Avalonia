using HiveShock.Configuration;

namespace HiveShock.Tests.Configuration;

public class HiddenProfileStoreTests
{
    private static LoadedGameProfile Profile(string id, bool custom = false) => new()
    {
        Info = new GameProfileInfo { Id = id, DisplayName = id },
        Directory = id,
        EffectsPath = "effects.json",
        GiftsPath = "gifts.json",
        ProfileJsonPath = "profile.json",
        IsCustom = custom,
    };

    private static HashSet<string> Set(params string[] ids) => new(ids, StringComparer.OrdinalIgnoreCase);

    private static readonly LoadedGameProfile[] All =
    [
        Profile("majora-mask"),
        Profile("star-fox-64"),
        Profile("mi-obs", custom: true),
    ];

    [Fact]
    public void Visible_leaves_out_hidden_catalog_profiles()
    {
        var visible = HiddenProfileStore.Visible(All, Set("STAR-FOX-64"));
        Assert.Equal(["majora-mask", "mi-obs"], visible.Select(p => p.Id));
    }

    [Fact]
    public void Visible_always_keeps_the_active_profile()
    {
        var visible = HiddenProfileStore.Visible(All, Set("star-fox-64"), activeId: "star-fox-64");
        Assert.Contains(visible, p => p.Id == "star-fox-64");
    }

    [Fact]
    public void Custom_profiles_are_never_hidden_even_if_listed()
    {
        Assert.Contains(HiddenProfileStore.Visible(All, Set("mi-obs")), p => p.Id == "mi-obs");
        Assert.Empty(HiddenProfileStore.Hidden(All, Set("mi-obs")));
    }

    [Fact]
    public void Hidden_lists_only_the_hidden_catalog_profiles()
    {
        Assert.Equal(["star-fox-64"], HiddenProfileStore.Hidden(All, Set("star-fox-64", "no-existe")).Select(p => p.Id));
    }

    [Fact]
    public void A_custom_profile_cannot_be_hidden()
    {
        Assert.Throws<InvalidOperationException>(() => HiddenProfileStore.EnsureCanHide(All[2], All));
    }

    [Fact]
    public void The_last_visible_profile_cannot_be_hidden()
    {
        var only = new[] { Profile("majora-mask") };
        Assert.Throws<InvalidOperationException>(() => HiddenProfileStore.EnsureCanHide(only[0], only));
        HiddenProfileStore.EnsureCanHide(All[0], All); // hay otros: se puede
    }

    [Fact]
    public void Fallback_prefers_a_catalog_profile_other_than_the_one_leaving()
    {
        Assert.Equal("star-fox-64", HiddenProfileStore.Fallback(All, "majora-mask")?.Id);
        Assert.Equal("majora-mask", HiddenProfileStore.Fallback(All, "mi-obs")?.Id);
    }

    [Fact]
    public void Fallback_uses_a_custom_profile_when_no_catalog_one_is_left()
    {
        var visible = new[] { Profile("majora-mask"), Profile("mi-obs", custom: true) };
        Assert.Equal("mi-obs", HiddenProfileStore.Fallback(visible, "majora-mask")?.Id);
        Assert.Null(HiddenProfileStore.Fallback([Profile("majora-mask")], "majora-mask"));
    }
}
