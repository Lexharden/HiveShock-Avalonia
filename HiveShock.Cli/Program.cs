using System.Text;
using HiveShock.Hosting;
using HiveShock.Localization;
using HiveShock.Logging;
using HiveShock.Ui;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
Console.InputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

// El idioma (el guardado o HIVESHOCK_LANG) va antes que cualquier texto. El registro siempre va en español.
var languageChosen = LanguageStore.ApplyAtStartup();

await using var runtime = BridgeRuntime.Create(args);
var options = runtime.Options;

if (options.ListEffectsOnly)
{
    foreach (var (id, label) in runtime.Effects.ListEntries())
    {
        Console.WriteLine($"{id,-16}  {label}");
    }

    return;
}

if (!options.SkipMenu)
{
    // Primera vez con menú: elegir idioma (Enter = el del sistema).
    if (!languageChosen)
    {
        LanguageStore.Choose(LanguagePrompt.Ask() ?? LanguageStore.SystemSuggestion());
    }

    var menu = new ConsoleMenu(
        runtime,
        runtime.Effects,
        runtime.Gifts,
        runtime.Catalog,
        runtime.GiftsPath,
        runtime.EffectsPath);
    if (!menu.Run())
    {
        return;
    }
}

var mode = options.DevMode
    ? BridgeRunMode.Sdk
    : options.CaptureOnly
        ? BridgeRunMode.Capture
        : BridgeRunMode.Live;

Console.WriteLine("=================================================");
Console.WriteLine("  HiveShock");
Console.WriteLine("  " + Loc.T("cli.tagline"));
Console.WriteLine("  Dev Yafel GH");
Console.WriteLine("=================================================");
Console.WriteLine($"{Loc.T("cli.status.profile")} {runtime.Profile.DisplayName} ({runtime.Profile.Id})");
if (mode == BridgeRunMode.Sdk)
{
    Console.WriteLine($"{Loc.T("cli.mode"),-7}{Loc.T("cli.mode_test")}");
    Console.WriteLine($"{Loc.T("cli.mode_test"),-7} 127.0.0.1:{options.TestPort}");
}
else if (mode == BridgeRunMode.Capture)
{
    Console.WriteLine($"{Loc.T("cli.mode"),-7}{Loc.T("cli.mode_capture")}");
    Console.WriteLine($"TikTok  @{options.TikTokUniqueId}");
    Console.WriteLine($"{Loc.T("cli.status.catalog")}  {runtime.Catalog.Count}");
}
else
{
    Console.WriteLine($"{Loc.T("cli.mode"),-7}{Loc.T("cli.mode_live")}");
    Console.WriteLine($"TikTok  @{options.TikTokUniqueId} ({(options.TikTokEnabled ? "on" : "off")})");
    Console.WriteLine($"Twitch  @{options.TwitchUserLogin} ({(options.TwitchEnabled ? "on" : "off")})");
}

if (mode != BridgeRunMode.Capture)
{
    Console.WriteLine($"{Loc.T("cli.status.game"),-7}{options.GameHost}:{options.GamePort}{(options.DryRun ? "  dry-run" : "")}");
}

if (mode == BridgeRunMode.Live)
{
    Console.WriteLine();
    runtime.Gifts.PrintRules();
}

Console.WriteLine();
Console.WriteLine(Loc.T("cli.ctrl_c"));
Console.WriteLine();

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    _ = runtime.StopAsync();
};

try
{
    await runtime.StartAsync(mode).ConfigureAwait(false);
    await runtime.WaitUntilStoppedAsync().ConfigureAwait(false);
}
finally
{
    BridgeLog.Close();
}
