using HiveShock.Configuration;
using HiveShock.Localization;
using HiveShock.Mobile.ViewModels;

namespace HiveShock.Tests.Mobile;

/// <summary>Textos del móvil que dependen del idioma y no deben romper lo que se guarda.</summary>
public sealed class MobileLocalizationTests
{
    [Fact]
    public void Property_kind_is_shown_in_the_app_language_and_read_in_any()
    {
        using var isolation = Loc.Instance.Isolate();
        Loc.Instance.SetLanguage("en");
        var model = new EditableEffectProperty { Kind = EditableValueKind.Number };
        var row = new ProfileEffectPropertyRow(model);

        Assert.Equal("Number", row.KindText);
        Assert.Contains(row.KindText, ProfileEffectPropertyRow.KindOptions);

        // Un texto elegido antes de cambiar de idioma sigue valiendo.
        row.KindText = Loc.Instance.FormatIn("es", "value_kind.bool");
        Assert.Equal(EditableValueKind.Bool, model.Kind);

        row.KindText = "Text";
        Assert.Equal(EditableValueKind.Text, model.Kind);
    }

    [Fact]
    public void Gift_row_texts_follow_the_language()
    {
        using var isolation = Loc.Instance.Isolate();
        var row = new GiftMapRow(new EditableGift { Gift = "Rosa", Effect = "heal", Diamonds = 1 });
        Assert.Equal("1 diamante", row.DiamondsText);

        Loc.Instance.SetLanguage("en");
        Assert.Equal("1 diamond", row.DiamondsText);
        row.Diamonds = 5;
        Assert.Equal("5 diamonds", row.DiamondsText);
    }
}
