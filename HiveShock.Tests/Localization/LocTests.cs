using System.Globalization;
using HiveShock.Localization;

namespace HiveShock.Tests.Localization;

/// <summary>El idioma es global: estas pruebas lo cambian y por eso no corren a la vez que las demás.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class LanguageCollection
{
    public const string Name = "Idioma global";
}

[Collection(LanguageCollection.Name)]
public sealed class LocTests
{
    // Las pruebas que cambian el idioma lo hacen dentro de Loc.Instance.Isolate(): solo en su flujo, para que las
    // demás (que corren a la vez) sigan en español. Tiene que ser dentro del método: xUnit no conserva lo que el
    // constructor pone en el flujo.

    [Fact]
    public void Starts_in_spanish()
    {
        Assert.Equal("es", Loc.Instance.Language.Code);
        Assert.Equal("Vidas", Loc.T("overlay_title.lives"));
    }

    [Fact]
    public void Switching_language_changes_texts_and_raises_the_event()
    {
        using var isolation = Loc.Instance.Isolate();
        var raised = 0;
        void OnChanged(object? s, EventArgs e) => raised++;
        Loc.Instance.LanguageChanged += OnChanged;
        try
        {
            Loc.Instance.SetLanguage("en");
            Assert.Equal("Lives", Loc.T("overlay_title.lives"));
            Loc.Instance.SetLanguage("pt-BR");
            Assert.Equal("Vidas", Loc.T("overlay_title.lives"));
            Assert.Equal("Presentes", Loc.T("overlay_title.gifts"));

            // Mismo idioma: no avisa otra vez.
            Loc.Instance.SetLanguage("PT-br");
            Assert.Equal(2, raised);
        }
        finally
        {
            Loc.Instance.LanguageChanged -= OnChanged;
        }
    }

    [Fact]
    public void Unknown_language_falls_back_to_spanish()
    {
        using var isolation = Loc.Instance.Isolate();
        Loc.Instance.SetLanguage("en");
        var applied = Loc.Instance.SetLanguage("xx-YY");

        Assert.Equal("es", applied.Code);
        Assert.Equal("Vidas", Loc.T("overlay_title.lives"));
    }

    [Fact]
    public void Unknown_key_returns_the_key_and_is_recorded()
    {
        const string key = "prueba.clave_que_no_existe";

        Assert.Equal(key, Loc.T(key));
        Assert.Contains(key, Loc.Instance.MissingKeys);
    }

    [Fact]
    public void Format_uses_the_language_culture()
    {
        using var isolation = Loc.Instance.Isolate();
        Loc.Instance.SetLanguage("en");
        Assert.Equal("12,345 points", Loc.T("reward.points", 12345));

        Loc.Instance.SetLanguage("es");
        var expected = 12345.ToString("N0", CultureInfo.GetCultureInfo("es")) + " puntos";
        Assert.Equal(expected, Loc.T("reward.points", 12345));
    }

    [Fact]
    public void Broken_template_returns_the_text_instead_of_throwing()
    {
        // Falta el argumento {1}: no rompe la ventana.
        var text = Loc.T("catalog_pick.count_filtered", 3);

        Assert.Equal(Loc.T("catalog_pick.count_filtered"), text);
    }

    [Theory]
    [InlineData("es", 0, "{0} metas")]
    [InlineData("es", 1, "{0} meta")]
    [InlineData("es", 2, "{0} metas")]
    [InlineData("en", 0, "{0} goals")]
    [InlineData("en", 1, "{0} goal")]
    [InlineData("pt-BR", 0, "{0} meta")]
    [InlineData("pt-BR", 1, "{0} meta")]
    [InlineData("pt-BR", 2, "{0} metas")]
    public void Plural_picks_the_form_of_each_language(string code, int count, string template)
    {
        using var isolation = Loc.Instance.Isolate();
        Loc.Instance.SetLanguage(code);

        Assert.Equal(string.Format(CultureInfo.InvariantCulture, template, count), Loc.Instance.Plural("goal_board.count", count));
    }

    [Fact]
    public void Default_overlay_titles_follow_the_language_and_custom_ones_are_kept()
    {
        using var isolation = Loc.Instance.Isolate();
        Loc.Instance.SetLanguage("en");

        Assert.Equal("Lives", OverlayTitles.ResolveCounter("Vidas", livesMode: true));
        Assert.Equal("Deaths", OverlayTitles.ResolveCounter("  ", livesMode: false));
        Assert.Equal("Deaths", OverlayTitles.ResolveCounter("mortes", livesMode: true));
        Assert.Equal("Gifts", OverlayTitles.ResolveGifts("Regalos"));
        Assert.Equal("Mis caídas", OverlayTitles.ResolveCounter("Mis caídas", livesMode: false));
        Assert.True(OverlayTitles.IsCounterDefault("Muertes"));
        Assert.False(OverlayTitles.IsCounterDefault("Mis caídas"));
    }

    [Fact]
    public void Observe_pushes_the_text_now_and_on_every_change_until_disposed()
    {
        using var isolation = Loc.Instance.Isolate();
        var seen = new List<string>();
        var subscription = Loc.Instance.Observe("overlay_title.lives").Subscribe(new Recorder(seen));

        Loc.Instance.SetLanguage("en");
        subscription.Dispose();
        Loc.Instance.SetLanguage("pt-BR");

        Assert.Equal(["Vidas", "Lives"], seen);
        GC.KeepAlive(subscription);
    }

    private sealed class Recorder(List<string> into) : IObserver<string>
    {
        public void OnNext(string value) => into.Add(value);

        public void OnError(Exception error) => throw error;

        public void OnCompleted()
        {
        }
    }
}

public sealed class LanguagesTests
{
    [Theory]
    [InlineData("es-ES", "es")]
    [InlineData("es-MX", "es")]
    [InlineData("en-US", "en")]
    [InlineData("en-GB", "en")]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("pt-PT", "pt-BR")]
    [InlineData("pt", "pt-BR")]
    [InlineData("fr-FR", "es")]
    [InlineData("", "es")]
    [InlineData(null, "es")]
    public void Match_picks_the_closest_supported_language(string? culture, string expected) =>
        Assert.Equal(expected, Languages.Match(culture).Code);

    [Fact]
    public void Find_is_exact_and_case_insensitive()
    {
        Assert.Equal("pt-BR", Languages.Find("PT-BR")?.Code);
        Assert.Null(Languages.Find("pt"));
        Assert.Null(Languages.Find(null));
    }

    [Fact]
    public void Codes_are_unique_and_native_names_are_set()
    {
        Assert.Equal(Languages.All.Count, Languages.All.Select(l => l.Code.ToLowerInvariant()).Distinct().Count());
        Assert.All(Languages.All, l => Assert.False(string.IsNullOrWhiteSpace(l.NativeName)));
    }

    [Fact]
    public void Parse_flattens_groups_and_rejects_bad_files()
    {
        var table = Loc.Parse("""{ "a": { "b": "uno", "c": { "d": "dos" } }, "e": "tres" }""");

        Assert.Equal("uno", table["a.b"]);
        Assert.Equal("dos", table["a.c.d"]);
        Assert.Equal("tres", table["e"]);
        Assert.Throws<InvalidDataException>(() => Loc.Parse("""{ "a": 1 }"""));
        Assert.Throws<InvalidDataException>(() => Loc.Parse("""{ "a.b": "x", "a": { "b": "y" } }"""));
        Assert.Empty(Loc.Parse(null));
    }

    [Fact]
    public void FormatIn_uses_the_requested_language_whatever_is_chosen()
    {
        using var isolation = Loc.Instance.Isolate();
        Loc.Instance.SetLanguage("en");

        Assert.Equal("Regalo Rosa ×3", Loc.Instance.FormatIn("es", "viewer_what.gift", "Rosa", 3));
        Assert.Equal("Gift Rosa ×3", Loc.T("viewer_what.gift", "Rosa", 3));
        Assert.Equal("Regalo Rosa ×3", Loc.Instance.FormatIn("xx", "viewer_what.gift", "Rosa", 3)); // desconocido → es
    }

    [Fact]
    public void LocText_follows_the_language_and_keeps_spanish_for_the_log()
    {
        using var isolation = Loc.Instance.Isolate();
        var text = LocText.Of("viewer_what.likes", 50);
        Assert.Equal("50 likes", text.ToString());

        Loc.Instance.SetLanguage("pt-BR");
        Assert.Equal("50 curtidas", text.ToString());
        Assert.Equal("50 likes", text.Spanish);

        LocText plain = "!saltar";
        Assert.Equal("!saltar", plain.ToString());
        Assert.Equal("!saltar", plain.Spanish);
    }

    [Fact]
    public void Isolated_language_does_not_leak_to_the_rest_of_the_app()
    {
        using var isolation = Loc.Instance.Isolate();
        Loc.Instance.SetLanguage("en");
        Assert.Equal("Lives", Loc.T("overlay_title.lives"));

        // Un hilo que no hereda este flujo ve el idioma de la app (el resto de pruebas, la interfaz).
        var outside = "";
        Thread reader;
        using (ExecutionContext.SuppressFlow())
        {
            reader = new Thread(() => outside = Loc.T("overlay_title.lives"));
            reader.Start();
        }

        reader.Join();

        Assert.Equal("Vidas", outside);
    }
}
