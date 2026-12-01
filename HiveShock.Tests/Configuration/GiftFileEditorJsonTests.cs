using HiveShock.Configuration;

namespace HiveShock.Tests.Configuration;

public sealed class GiftFileEditorJsonTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "hiveshock-gfe-" + Guid.NewGuid().ToString("N"));

    public GiftFileEditorJsonTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void ToJson_is_exactly_what_Save_writes_and_does_not_touch_the_file()
    {
        var path = Path.Combine(_dir, "gifts.json");
        File.WriteAllText(path, """{ "gifts": [ { "gift": "Rose", "effect": "heal" } ] }""");
        var editor = new GiftFileEditor(path);
        editor.Load();
        var before = File.ReadAllText(path);

        var json = editor.ToJson();

        Assert.Equal(before, File.ReadAllText(path));
        editor.Save();
        Assert.Equal(json + Environment.NewLine, File.ReadAllText(path));
    }

    [Fact]
    public void Reloading_the_saved_file_gives_the_same_json()
    {
        var path = Path.Combine(_dir, "gifts.json");
        File.WriteAllText(path, """{ "gifts": [ { "gift": "Rose", "effect": "heal", "min": 3 } ], "chat": { "enabled": true, "commands": { "salta": "jump" } } }""");
        var first = new GiftFileEditor(path);
        first.Load();
        first.Save();

        var second = new GiftFileEditor(path);
        second.Load();

        Assert.Equal(first.ToJson(), second.ToJson());
    }
}
