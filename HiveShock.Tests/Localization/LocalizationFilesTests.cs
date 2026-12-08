using System.Text.RegularExpressions;
using HiveShock.Localization;

namespace HiveShock.Tests.Localization;

/// <summary>
/// Los archivos de textos: cada idioma registrado tiene el suyo, con las mismas claves que el español, los mismos
/// huecos (<c>{0}</c>, <c>{gift}</c>…) y nada vacío. Y toda clave que usa la interfaz existe.
/// </summary>
public sealed partial class LocalizationFilesTests
{
    public static TheoryData<string> Codes()
    {
        var data = new TheoryData<string>();
        foreach (var language in Languages.All)
        {
            data.Add(language.Code);
        }

        return data;
    }

    [Fact]
    public void Every_registered_language_has_a_file_and_every_file_is_registered()
    {
        var embedded = Loc.EmbeddedCodes().Order(StringComparer.OrdinalIgnoreCase).ToList();
        var registered = Languages.All.Select(l => l.Code).Order(StringComparer.OrdinalIgnoreCase).ToList();

        Assert.Equal(registered, embedded);
    }

    [Fact]
    public void Default_language_is_spanish_and_listed_first()
    {
        Assert.Equal("es", Languages.DefaultCode);
        Assert.Equal("es", Languages.All[0].Code);
        Assert.NotEmpty(Loc.LoadTable("es"));
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public void Language_has_exactly_the_spanish_keys(string code)
    {
        var spanish = Loc.LoadTable(Languages.DefaultCode);
        var table = Loc.LoadTable(code);

        Assert.Empty(spanish.Keys.Except(table.Keys).Order(StringComparer.Ordinal));
        Assert.Empty(table.Keys.Except(spanish.Keys).Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public void Language_has_no_empty_texts(string code)
    {
        var empty = Loc.LoadTable(code).Where(p => string.IsNullOrWhiteSpace(p.Value)).Select(p => p.Key);

        Assert.Empty(empty);
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public void Placeholders_match_spanish(string code)
    {
        var spanish = Loc.LoadTable(Languages.DefaultCode);
        var mismatched = Loc.LoadTable(code)
            .Where(p => spanish.TryGetValue(p.Key, out var es) && !Holes(es).SetEquals(Holes(p.Value)))
            .Select(p => p.Key)
            .ToList();

        Assert.Empty(mismatched);
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public void Every_text_formats_without_errors(string code)
    {
        var culture = Languages.Find(code)!.Culture;
        var args = Enumerable.Range(0, 6).Select(object? (i) => 1).ToArray();
        var broken = new List<string>();
        foreach (var (key, text) in Loc.LoadTable(code))
        {
            if (!IndexHole().IsMatch(text))
            {
                continue;
            }

            try
            {
                _ = string.Format(culture, text, args);
            }
            catch (FormatException)
            {
                broken.Add(key);
            }
        }

        Assert.Empty(broken);
    }

    [Fact]
    public void Plural_keys_have_both_forms()
    {
        var spanish = Loc.LoadTable(Languages.DefaultCode);
        var stems = spanish.Keys.Where(k => k.EndsWith(".one", StringComparison.Ordinal) || k.EndsWith(".other", StringComparison.Ordinal))
            .Select(k => k[..k.LastIndexOf('.')])
            .Distinct();

        Assert.All(stems, stem =>
        {
            Assert.True(spanish.ContainsKey(stem + ".one"), stem + ".one");
            Assert.True(spanish.ContainsKey(stem + ".other"), stem + ".other");
        });
    }

    [Fact]
    public void Every_key_used_by_the_interface_exists()
    {
        var spanish = Loc.LoadTable(Languages.DefaultCode);
        var root = RepoRoot();
        var missing = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var file in SourceFiles(root, "*.axaml"))
        {
            foreach (Match m in XamlKey().Matches(File.ReadAllText(file)))
            {
                Require(m.Groups[1].Value, file);
            }
        }

        foreach (var file in SourceFiles(root, "*.cs"))
        {
            var code = string.Join('\n', File.ReadLines(file).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            foreach (Match m in CodeKey().Matches(code).Concat(OptionKey().Matches(code)))
            {
                Require(m.Groups[1].Value, file);
            }

            foreach (Match m in PluralKey().Matches(code))
            {
                Require(m.Groups[1].Value + ".one", file);
                Require(m.Groups[1].Value + ".other", file);
            }
        }

        Assert.Empty(missing);

        void Require(string key, string file)
        {
            if (!spanish.ContainsKey(key))
            {
                missing.Add($"{key} ({Path.GetFileName(file)})");
            }
        }
    }

    private static HashSet<string> Holes(string text) =>
        [.. AnyHole().Matches(text).Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value)];

    private static IEnumerable<string> SourceFiles(string root, string pattern) =>
        Directory.EnumerateDirectories(root, "HiveShock.*")
            .Where(d => !Path.GetFileName(d).Equals("HiveShock.Tests", StringComparison.OrdinalIgnoreCase))
            .SelectMany(d => Directory.EnumerateFiles(d, pattern, SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                        !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "HiveShock.Core", "Localization", "Strings")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }

    // {0}, {1:N0}… o un hueco con nombre de las plantillas de overlays ({gift}, {effect}…).
    [GeneratedRegex(@"\{(\d+)(?:[,:][^}]*)?\}|\{([a-z]+)\}")]
    private static partial Regex AnyHole();

    [GeneratedRegex(@"\{\d+(?:[,:][^}]*)?\}")]
    private static partial Regex IndexHole();

    [GeneratedRegex(@"\{i18n:Tr ([\w.\-]+)\}")]
    private static partial Regex XamlKey();

    // Loc.T("clave"…) y .Tr(Propiedad, "clave").
    [GeneratedRegex(@"(?:Loc\.T\(|\.Tr\([^,()]+,\s*)""([\w.\-]+)""")]
    private static partial Regex CodeKey();

    // Opciones de los selectores, que reciben la clave (ChoiceGroup.Add("choice.arriba", …)).
    [GeneratedRegex(@"""((?:choice|choice_tip|color)\.\w+)""")]
    private static partial Regex OptionKey();

    [GeneratedRegex(@"Plural\(""([\w.\-]+)""")]
    private static partial Regex PluralKey();
}
