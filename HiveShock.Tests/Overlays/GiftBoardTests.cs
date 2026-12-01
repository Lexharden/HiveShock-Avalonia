using System.Text.Json;
using HiveShock.Configuration;
using HiveShock.Overlays;

namespace HiveShock.Tests.Overlays;

public sealed class GiftBoardTests
{
    private static EditableGift Gift(string name, int? diamonds = null, bool overlay = true, string id = "", params string[] also) =>
        new() { Gift = name, Diamonds = diamonds, Overlay = overlay, Id = id, Also = also.ToList() };

    private static readonly EditableGift[] Sample =
    [
        Gift("Rosa", 1),
        Gift("León", 29999),
        Gift("Oculto", 5, overlay: false),
        Gift("Corazón", 10),
        Gift("Sin precio"),
        Gift("Dona", 30),
    ];

    [Fact]
    public void Arrange_keeps_only_overlay_gifts_in_list_order_by_default()
    {
        var items = GiftBoard.Arrange(Sample, GiftBoardSettings.Default);
        Assert.Equal(["Rosa", "León", "Corazón", "Sin precio", "Dona"], items.Select(i => i.Name));
    }

    [Fact]
    public void Arrange_sorts_by_price_with_unpriced_gifts_last()
    {
        var cheap = GiftBoard.Arrange(Sample, new GiftBoardSettings { Sort = GiftBoard.SortCheap });
        Assert.Equal(["Rosa", "Corazón", "Dona", "León", "Sin precio"], cheap.Select(i => i.Name));

        var expensive = GiftBoard.Arrange(Sample, new GiftBoardSettings { Sort = GiftBoard.SortExpensive });
        Assert.Equal(["León", "Dona", "Corazón", "Rosa", "Sin precio"], expensive.Select(i => i.Name));
    }

    [Fact]
    public void Arrange_uses_the_overlay_text_as_label()
    {
        var gift = Gift("Rose");
        gift.OverlayText = "Rosa +1 vida";
        Assert.Equal("Rosa +1 vida", GiftBoard.Arrange([gift], GiftBoardSettings.Default).Single().Label);
    }

    [Fact]
    public void Pages_split_the_list_and_wrap_around()
    {
        var settings = new GiftBoardSettings { Columns = 2, Rows = 1 };
        var items = Enumerable.Range(0, 5).ToList();

        Assert.True(GiftBoard.Rotates(items.Count, settings));
        Assert.Equal(3, GiftBoard.PageCount(items.Count, settings));
        Assert.Equal(2, GiftBoard.SlotCount(items.Count, settings));
        Assert.Equal([0, 1], GiftBoard.Page(items, 0, settings));
        Assert.Equal([4], GiftBoard.Page(items, 2, settings));
        Assert.Equal([0, 1], GiftBoard.Page(items, 3, settings));
        Assert.Equal([4], GiftBoard.Page(items, -1, settings));
        Assert.Equal(2, GiftBoard.PageOf(4, settings));
    }

    [Fact]
    public void Without_rotation_every_gift_is_shown_at_once()
    {
        var settings = new GiftBoardSettings { Columns = 2, Rows = 1, Rotate = false };
        var items = Enumerable.Range(0, 5).ToList();

        Assert.False(GiftBoard.Rotates(items.Count, settings));
        Assert.Equal(1, GiftBoard.PageCount(items.Count, settings));
        Assert.Equal(5, GiftBoard.SlotCount(items.Count, settings));
        Assert.Equal(items, GiftBoard.Page(items, 0, settings));
        Assert.Equal(0, GiftBoard.PageOf(4, settings));
    }

    [Fact]
    public void Fewer_gifts_than_slots_do_not_rotate()
    {
        var settings = new GiftBoardSettings { Columns = 3, Rows = 2 };
        Assert.False(GiftBoard.Rotates(4, settings));
        Assert.Equal(4, GiftBoard.SlotCount(4, settings));
    }

    [Fact]
    public void Slot_swap_brings_in_the_next_hidden_gift_and_cycles_slots()
    {
        // 3 huecos con 0,1,2 de 5 regalos: entra el 3 en el hueco 0, luego el 4 en el hueco 1.
        Assert.Equal((0, 3), GiftBoard.NextSlotSwap([0, 1, 2], 5, slot: 0, cursor: 3));
        Assert.Equal((1, 4), GiftBoard.NextSlotSwap([3, 1, 2], 5, slot: 1, cursor: 4));
        // El cursor da la vuelta y salta lo que ya se ve.
        Assert.Equal((2, 0), GiftBoard.NextSlotSwap([3, 4, 2], 5, slot: 2, cursor: 5));
        Assert.Null(GiftBoard.NextSlotSwap([0, 1, 2], 3, slot: 0, cursor: 0));
    }

    [Fact]
    public void Normalized_clamps_numbers_and_rejects_unknown_choices()
    {
        var wild = new GiftBoardSettings
        {
            Columns = 40, Rows = 0, CardStyle = "giant", ImageSize = double.NaN, Gap = -3, CornerRadius = 0,
            Sort = "random", RotateMode = "TARJETA", RotateSeconds = 0.5, Transition = "ZOOM", TransitionMs = 99999,
            HitEffect = "explode", AccentColor = "#ff00aa",
        }.Normalized();

        Assert.Equal(8, wild.Columns);
        Assert.Equal(1, wild.Rows);
        Assert.Equal(GiftBoard.StyleTile, wild.CardStyle);
        Assert.Equal(64, wild.ImageSize);
        Assert.Equal(10, wild.Gap);
        Assert.Equal(0, wild.CornerRadius);
        Assert.Equal(GiftBoard.SortManual, wild.Sort);
        Assert.Equal(GiftBoard.RotatePage, wild.RotateMode);
        Assert.Equal(2, wild.RotateSeconds);
        Assert.Equal(GiftBoard.TransitionZoom, wild.Transition);
        Assert.Equal(2000, wild.TransitionMs);
        Assert.Equal(GiftBoard.HitPulse, wild.HitEffect);
        Assert.Equal("#FF00AA", wild.AccentColor);
        Assert.Equal("", (new GiftBoardSettings { AccentColor = "red" }).Normalized().AccentColor);
    }

    [Fact]
    public void Settings_survive_a_json_round_trip()
    {
        var original = new GiftBoardSettings { Columns = 5, Rows = 1, RotateMode = GiftBoard.RotateSlot, AccentColor = "#25D9F5" };
        var json = JsonSerializer.Serialize(original, UserDataStore.JsonOptions);
        Assert.Equal(original, JsonSerializer.Deserialize<GiftBoardSettings>(json, UserDataStore.JsonOptions));
    }

    [Fact]
    public void Items_match_by_id_name_or_alias_ignoring_case()
    {
        var item = GiftBoard.Arrange([Gift("Rose", id: "5655", also: "Rosa")], GiftBoardSettings.Default).Single();
        Assert.True(item.Matches("whatever", "5655"));
        Assert.True(item.Matches("ROSE", null));
        Assert.True(item.Matches("rosa", ""));
        Assert.False(item.Matches("Lion", "1"));
    }
}
