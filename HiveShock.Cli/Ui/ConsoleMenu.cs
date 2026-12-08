using HiveShock;
using HiveShock.Configuration;
using HiveShock.Hosting;
using HiveShock.Live;
using HiveShock.Localization;

namespace HiveShock.Ui;

public sealed class ConsoleMenu
{
    private readonly BridgeRuntime _runtime;
    private readonly BridgeOptions _options;
    private readonly EffectCatalog _effects;
    private readonly GiftConfigStore _gifts;
    private readonly GiftCatalogStore _catalog;
    private readonly string _giftsPath;

    public ConsoleMenu(
        BridgeRuntime runtime,
        EffectCatalog effects,
        GiftConfigStore gifts,
        GiftCatalogStore catalog,
        string giftsPath,
        string effectsPath)
    {
        _runtime = runtime;
        _options = runtime.Options;
        _effects = effects;
        _gifts = gifts;
        _catalog = catalog;
        _giftsPath = giftsPath;
        _ = effectsPath;
    }

    /// <returns>true = start bridge, false = exit</returns>
    public bool Run()
    {
        while (true)
        {
            ClearScreen();
            PrintHeader();
            PrintStatus();
            Console.WriteLine();
            Console.WriteLine($"  [1] {Loc.T("cli.menu.start")}");
            Console.WriteLine($"  [2] {Loc.T("cli.menu.capture")}");
            Console.WriteLine($"  [3] {Loc.T("cli.menu.gifts")}");
            Console.WriteLine($"  [4] {Loc.T("cli.menu.catalog")}");
            Console.WriteLine($"  [5] {Loc.T("cli.menu.channels")}");
            Console.WriteLine($"  [6] {Loc.T("cli.menu.effects")}");
            Console.WriteLine($"  [7] {Loc.T("cli.menu.dry_run", OnOff(_options.DryRun))}");
            Console.WriteLine($"  [8] {Loc.T("cli.menu.test_mode")}");
            Console.WriteLine($"  [9] {Loc.T("cli.menu.language")}  ({Loc.Instance.Language.NativeName})");
            Console.WriteLine($"  [0] {Loc.T("cli.menu.exit")}");
            Console.WriteLine();
            Console.Write("> ");

            switch ((Console.ReadLine() ?? "").Trim())
            {
                case "1":
                case "":
                    if (!RequireLivePorts())
                    {
                        continue;
                    }

                    _options.DevMode = false;
                    _options.CaptureOnly = false;
                    ClearScreen();
                    return true;

                case "2":
                    if (!RequireTikTok())
                    {
                        continue;
                    }

                    _options.DevMode = false;
                    _options.CaptureOnly = true;
                    ClearScreen();
                    return true;

                case "3":
                    ManageGiftsMenu();
                    break;

                case "4":
                    CatalogMenu();
                    break;

                case "5":
                    ChangePorts();
                    break;

                case "6":
                    ListEffects();
                    Pause();
                    break;

                case "7":
                    _options.DryRun = !_options.DryRun;
                    break;

                case "8":
                    _options.DevMode = true;
                    _options.CaptureOnly = false;
                    _options.DisableTestServer = false;
                    ClearScreen();
                    return true;

                case "9":
                    ChooseLanguage();
                    break;

                case "0":
                case "q":
                case "Q":
                    return false;
            }
        }
    }

    private bool RequireLivePorts()
    {
        if (_options.HasAnyLivePort)
        {
            return true;
        }

        Console.WriteLine();
        Console.WriteLine(Loc.T("cli.need_live_port"));
        Pause();
        return false;
    }

    private bool RequireTikTok()
    {
        if (_options.TikTokReady)
        {
            return true;
        }

        Console.WriteLine();
        Console.WriteLine(Loc.T("cli.need_tiktok"));
        Pause();
        return false;
    }

    private void PrintHeader()
    {
        Console.WriteLine("=================================================");
        Console.WriteLine("  HiveShock");
        Console.WriteLine("  " + Loc.T("cli.tagline"));
        Console.WriteLine("=================================================");
    }

    private void PrintStatus()
    {
        var tiktok = string.IsNullOrWhiteSpace(_options.TikTokUniqueId)
            ? Loc.T("cli.no_user")
            : "@" + _options.TikTokUniqueId;
        var twitch = string.IsNullOrWhiteSpace(_options.TwitchUserLogin)
            ? Loc.T("cli.no_account")
            : "@" + _options.TwitchUserLogin;

        Console.WriteLine();
        Console.WriteLine($"  {"TikTok",-10}{OnOff(_options.TikTokEnabled)}  {tiktok}");
        Console.WriteLine($"  {"Twitch",-10}{OnOff(_options.TwitchEnabled)}  {twitch}");
        Console.WriteLine($"  {Loc.T("cli.status.profile"),-10}{_options.ProfileId ?? Loc.T("cli.status.active")}");
        Console.WriteLine($"  {Loc.T("cli.status.game"),-10}{_options.GameHost}:{_options.GamePort}");
        Console.WriteLine($"  {Loc.T("cli.status.mappings"),-10}{_gifts.Snapshot.Groups.Count}");
        Console.WriteLine($"  {Loc.T("cli.status.catalog"),-10}{_catalog.Count}");
    }

    private static string OnOff(bool value) => value ? Loc.T("cli.yes") : Loc.T("cli.no");

    private void ChangePorts()
    {
        Console.WriteLine();
        Console.WriteLine($"  [1] {Loc.T("cli.ports.tiktok_user")}");
        Console.WriteLine($"  [2] {Loc.T("cli.ports.use_tiktok", OnOff(_options.TikTokEnabled))}");
        Console.WriteLine($"  [3] {Loc.T("cli.ports.twitch_login")}");
        Console.WriteLine($"  [4] {Loc.T("cli.ports.twitch_logout")}");
        Console.WriteLine($"  [5] {Loc.T("cli.ports.use_twitch", OnOff(_options.TwitchEnabled))}");
        Console.WriteLine($"  [Enter] {Loc.T("cli.back")}");
        Console.Write("> ");
        switch ((Console.ReadLine() ?? "").Trim())
        {
            case "1":
                ChangeTikTokUser();
                break;
            case "2":
                ToggleFlag("TIKTOK_ENABLED", v => _options.TikTokEnabled = v, _options.TikTokEnabled);
                break;
            case "3":
                LoginTwitch();
                break;
            case "4":
                _runtime.LogoutTwitch();
                Console.WriteLine(Loc.T("cli.twitch_logged_out"));
                Pause();
                break;
            case "5":
                ToggleFlag("TWITCH_ENABLED", v => _options.TwitchEnabled = v, _options.TwitchEnabled);
                break;
        }
    }

    private void ToggleFlag(string key, Action<bool> apply, bool current)
    {
        var next = !current;
        apply(next);
        try
        {
            EnvFileWriter.Upsert(EnvFileWriter.EnsureEnvPath(), key, next ? "1" : "0");
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            Pause();
        }
    }

    private void LoginTwitch()
    {
        Console.WriteLine();
        Console.WriteLine(Loc.T("cli.twitch_browser"));
        var progress = new Progress<TwitchDeviceStart>(start =>
        {
            Console.WriteLine();
            Console.WriteLine($"  {Loc.T("cli.twitch_code", start.UserCode)}");
            Console.WriteLine($"  {start.VerificationUri}");
        });
        try
        {
            _runtime.LoginTwitchAsync(progress, CancellationToken.None).GetAwaiter().GetResult();
            Console.WriteLine($"Twitch @{_options.TwitchUserLogin}");
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
        }

        Pause();
    }

    private void ChangeTikTokUser()
    {
        Console.WriteLine();
        Console.Write($"{Loc.T("cli.ports.tiktok_user")} [{_options.TikTokUniqueId}]: ");
        var input = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(input))
        {
            return;
        }

        var normalized = BridgeOptions.NormalizeUniqueId(input);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            Console.WriteLine(Loc.T("cli.invalid_user"));
            Pause();
            return;
        }

        _options.TikTokUniqueId = normalized;
        try
        {
            EnvFileWriter.Upsert(EnvFileWriter.EnsureEnvPath(), "TIKTOK_UNIQUE_ID", normalized);
            Console.WriteLine(Loc.T("cli.saved_user", normalized));
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
        }

        Pause();
    }

    private void ListEffects()
    {
        Console.WriteLine();
        Console.WriteLine($"  {Loc.T("cli.effects_title", _effects.Count)}");
        Console.WriteLine();
        foreach (var (id, label) in _effects.ListEntries())
        {
            Console.WriteLine($"  {id,-16}  {label}");
        }
    }

    private void ManageGiftsMenu()
    {
        var editor = new GiftFileEditor(_giftsPath);
        try
        {
            editor.Load();
        }
        catch (Exception ex)
        {
            Console.WriteLine(Loc.T("cli.gifts_read_failed", ex.Message));
            Pause();
            return;
        }

        var dirty = false;
        while (true)
        {
            ClearScreen();
            PrintHeader();
            Console.WriteLine();
            Console.WriteLine("  " + Loc.T("cli.menu.gifts"));
            if (dirty)
            {
                Console.WriteLine("  * " + Loc.T("cli.unsaved"));
            }

            Console.WriteLine();
            Console.WriteLine($"  #   {Loc.T("cli.col.name"),-22} {"Id",-10} {"Min",3}  {Loc.T("cli.col.each"),4}  {Loc.T("cli.col.effect")}");
            for (var i = 0; i < editor.Gifts.Count; i++)
            {
                var g = editor.Gifts[i];
                Console.WriteLine(
                    $"  {i + 1,2}  {Truncate(g.Gift, 20),-22} {Truncate(string.IsNullOrWhiteSpace(g.Id) ? "-" : g.Id, 9),-10} {g.MinCount,3}  {OnOff(g.Each),4}  {g.Effect}");
            }

            if (editor.Gifts.Count == 0)
            {
                Console.WriteLine("  " + Loc.T("cli.empty"));
            }

            Console.WriteLine();
            Console.WriteLine("  " + Loc.T("cli.gifts_keys"));
            Console.WriteLine("  " + Loc.T("cli.gifts_keys2"));
            Console.Write("> ");

            var raw = (Console.ReadLine() ?? "").Trim();
            if (raw is "0" or "q" or "Q")
            {
                if (dirty && !AskYes(Loc.T("cli.unsaved_exit"), defaultYes: false))
                {
                    continue;
                }

                return;
            }

            if (raw is "s" or "S")
            {
                try
                {
                    editor.Save();
                    ReloadGifts();
                    dirty = false;
                    Console.WriteLine(Loc.T("cli.saved"));
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.Message);
                }

                Pause();
                continue;
            }

            if (raw is "a" or "A")
            {
                OpenInNotepad(_giftsPath);
                Pause();
                try
                {
                    editor.Load();
                    ReloadGifts();
                    dirty = false;
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.Message);
                    Pause();
                }

                continue;
            }

            if (raw is "n" or "N")
            {
                EditableGift? created;
                if (_catalog.Count > 0)
                {
                    Console.WriteLine();
                    Console.WriteLine($"  [1] {Loc.T("cli.from_catalog")}");
                    Console.WriteLine($"  [2] {Loc.T("cli.manual")}");
                    Console.Write("> ");
                    var how = (Console.ReadLine() ?? "").Trim();
                    created = how switch
                    {
                        "2" => PromptGift(null),
                        "1" or "" => PromptGiftFromCatalog(),
                        _ => null,
                    };
                }
                else
                {
                    created = PromptGift(null);
                }

                if (created != null)
                {
                    editor.Add(created);
                    dirty = true;
                }

                continue;
            }

            if (int.TryParse(raw, out var bare) && TryResolveIndex(bare, editor.Gifts.Count, out var bareIdx))
            {
                if (ApplyEdit(editor, bareIdx))
                {
                    dirty = true;
                }

                continue;
            }

            if (raw.StartsWith("e", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith("b", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryReadIndex(raw, editor.Gifts.Count, out var index))
                {
                    continue;
                }

                if (raw.StartsWith("b", StringComparison.OrdinalIgnoreCase))
                {
                    if (AskYes(Loc.T("cli.delete_gift", editor.Gifts[index].Gift), defaultYes: false))
                    {
                        editor.RemoveAt(index);
                        dirty = true;
                    }

                    continue;
                }

                if (ApplyEdit(editor, index))
                {
                    dirty = true;
                }
            }
        }
    }

    private bool ApplyEdit(GiftFileEditor editor, int index)
    {
        var edited = PromptGift(editor.Gifts[index]);
        if (edited == null)
        {
            return false;
        }

        editor.Gifts[index].Gift = edited.Gift;
        editor.Gifts[index].Also = edited.Also;
        editor.Gifts[index].Id = edited.Id;
        editor.Gifts[index].Effect = edited.Effect;
        editor.Gifts[index].What = edited.What;
        editor.Gifts[index].Diamonds = edited.Diamonds;
        return true;
    }

    private EditableGift? PromptGiftFromCatalog()
    {
        var picked = PickCatalogGift();
        if (picked == null)
        {
            return null;
        }

        var primary = picked.PrimaryName;
        var also = new List<string>();
        void AddAlias(string? name)
        {
            if (string.IsNullOrWhiteSpace(name) ||
                string.Equals(name, primary, StringComparison.OrdinalIgnoreCase) ||
                also.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            also.Add(name);
        }

        AddAlias(picked.NameEn);
        AddAlias(picked.NameEs);
        foreach (var extra in picked.Also)
        {
            AddAlias(extra);
        }

        return PromptGift(new EditableGift
        {
            Gift = primary,
            Id = picked.Id,
            Also = also,
            Diamonds = picked.Diamonds,
            Effect = "impulse",
            What = "",
        });
    }

    private CatalogGift? PickCatalogGift()
    {
        _catalog.Load();
        var list = _catalog.ListSorted();
        if (list.Count == 0)
        {
            Console.WriteLine(Loc.T("cli.catalog_empty"));
            Pause();
            return null;
        }

        const int pageSize = 20;
        var page = 0;
        while (true)
        {
            ClearScreen();
            PrintHeader();
            Console.WriteLine();
            Console.WriteLine($"  {Loc.T("cli.pick_gift", list.Count)}");
            Console.WriteLine($"  #    {"Id",-10} {Loc.T("cli.col.diamonds"),4}  {Loc.T("cli.col.name")}");
            var start = page * pageSize;
            var end = Math.Min(start + pageSize, list.Count);
            for (var i = start; i < end; i++)
            {
                var g = list[i];
                Console.WriteLine(
                    $"  {i + 1,3}  {Truncate(string.IsNullOrWhiteSpace(g.Id) ? "-" : g.Id, 10),-10} {(g.Diamonds?.ToString() ?? "-"),4}  {Truncate(g.DisplayName, 40)}");
            }

            WritePagerFooter(list.Count > pageSize);
            var input = ReadPrompt();
            if (input is "0")
            {
                return null;
            }

            if (HandlePager(input, ref page, list.Count, pageSize))
            {
                continue;
            }

            if (int.TryParse(input, out var num) && num >= 1 && num <= list.Count)
            {
                return list[num - 1];
            }
        }
    }

    private void CatalogMenu()
    {
        while (true)
        {
            _catalog.Load();
            var list = _catalog.ListSorted();
            ClearScreen();
            PrintHeader();
            Console.WriteLine();
            Console.WriteLine($"  {Loc.T("cli.catalog_title", list.Count)}");
            Console.WriteLine($"  #    {"Id",-10} {Loc.T("cli.col.diamonds"),4}  {Loc.T("cli.col.seen"),5}  {Loc.T("cli.col.name")}");
            var show = Math.Min(list.Count, 40);
            for (var i = 0; i < show; i++)
            {
                var g = list[i];
                Console.WriteLine(
                    $"  {i + 1,3}  {Truncate(string.IsNullOrWhiteSpace(g.Id) ? "-" : g.Id, 10),-10} {(g.Diamonds?.ToString() ?? "-"),4}  {g.Seen,5}  {Truncate(g.DisplayName, 32)}");
            }

            if (list.Count > show)
            {
                Console.WriteLine($"  ... +{list.Count - show}");
            }

            if (list.Count == 0)
            {
                Console.WriteLine("  " + Loc.T("cli.catalog_empty_short"));
            }

            Console.WriteLine();
            Console.WriteLine("  " + Loc.T("cli.catalog_keys"));
            Console.Write("> ");
            var raw = (Console.ReadLine() ?? "").Trim();
            if (raw is "0" or "q" or "Q")
            {
                return;
            }

            if (raw is "a" or "A")
            {
                OpenInNotepad(_catalog.Path);
                Pause();
            }
            // R u otra tecla: recarga al redibujar
        }
    }

    private EditableGift? PromptGift(EditableGift? existing)
    {
        Console.WriteLine();
        Console.WriteLine("  " + (existing == null ? Loc.T("cli.new_gift") : existing.Gift));
        Console.WriteLine();

        var gift = ReadOrDefault(Loc.T("cli.col.name"), existing?.Gift ?? "");
        if (existing == null && string.IsNullOrWhiteSpace(gift))
        {
            return null;
        }

        var id = ReadOrDefault("Id", existing?.Id ?? "");
        var alsoRaw = ReadOrDefault(Loc.T("cli.alias"), existing == null ? "" : string.Join(", ", existing.Also));
        var diamondsRaw = ReadOrDefault(Loc.T("cli.diamonds_ref"), existing?.Diamonds?.ToString() ?? "");
        var minRaw = ReadOrDefault(Loc.T("cli.min_combo"), existing?.MinCount.ToString() ?? "1");
        var each = AskYes(Loc.T("cli.each_q"), defaultYes: existing?.Each == true);

        var effect = PickEffect(existing?.Effect ?? "impulse");
        if (effect == null)
        {
            return null;
        }

        var whatDefault = !string.IsNullOrWhiteSpace(existing?.What)
            ? existing.What
            : _effects.Describe(effect);
        var what = ReadOrDefault(Loc.T("cli.note"), whatDefault);

        int? diamonds = null;
        if (int.TryParse(diamondsRaw, out var d) && d >= 0)
        {
            diamonds = d;
        }

        var minCount = 1;
        if (int.TryParse(minRaw, out var mc) && mc > 0)
        {
            minCount = mc;
        }

        var also = alsoRaw
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => x.Length > 0)
            .ToList();

        Console.WriteLine();
        var comboHint = each ? Loc.T("cli.combo_each", minCount) : Loc.T("cli.combo_once", minCount);
        Console.WriteLine($"  {gift.Trim()} → {effect} ({_effects.Describe(effect)}) [{comboHint}]");
        if (!AskYes(Loc.T("cli.save_q"), defaultYes: true))
        {
            return null;
        }

        return new EditableGift
        {
            Gift = gift.Trim(),
            Id = id.Trim(),
            Also = also,
            Effect = effect,
            What = what.Trim(),
            Diamonds = diamonds,
            MinCount = minCount,
            Each = each,
        };
    }

    private string? PickEffect(string current)
    {
        const int pageSize = 14;
        var filter = "";
        var page = 0;

        while (true)
        {
            var entries = _effects.ListEntries(string.IsNullOrWhiteSpace(filter) ? null : filter);
            if (page * pageSize >= entries.Count && page > 0)
            {
                page = 0;
            }

            ClearScreen();
            PrintHeader();
            Console.WriteLine();
            Console.WriteLine("  " + Loc.T("cli.col.effect"));
            if (!string.IsNullOrWhiteSpace(current))
            {
                Console.WriteLine($"  {Loc.T("cli.current")}  {current} — {_effects.Describe(current)}");
            }

            if (!string.IsNullOrWhiteSpace(filter))
            {
                Console.WriteLine($"  {Loc.T("cli.search")}  \"{filter}\" ({entries.Count})");
            }

            Console.WriteLine();
            if (entries.Count == 0)
            {
                Console.WriteLine("  " + Loc.T("cli.no_results"));
            }
            else
            {
                var start = page * pageSize;
                var end = Math.Min(start + pageSize, entries.Count);
                var pages = Math.Max(1, (entries.Count + pageSize - 1) / pageSize);
                Console.WriteLine($"  #    {"Id",-16}  {Loc.T("cli.col.description"),-23}{page + 1}/{pages}");
                for (var i = start; i < end; i++)
                {
                    var (id, label) = entries[i];
                    var mark = string.Equals(id, current, StringComparison.OrdinalIgnoreCase) ? "*" : " ";
                    Console.WriteLine($"  {i + 1,3}{mark} {id,-16}  {Truncate(label, 34)}");
                }
            }

            Console.WriteLine();
            Console.WriteLine("  " + Loc.T("cli.effect_keys"));
            Console.Write("> ");
            var input = (Console.ReadLine() ?? "").Trim();

            if (input.Length == 0)
            {
                return string.IsNullOrWhiteSpace(current) ? null : current;
            }

            if (input is "0")
            {
                return null;
            }

            if (HandlePager(input, ref page, entries.Count, pageSize))
            {
                continue;
            }

            if (input is "l" or "L")
            {
                filter = "";
                page = 0;
                continue;
            }

            if (input.StartsWith('/'))
            {
                filter = input[1..].Trim();
                page = 0;
                continue;
            }

            if (int.TryParse(input, out var num) && num >= 1 && num <= entries.Count)
            {
                return entries[num - 1].Id;
            }

            var exact = entries.FirstOrDefault(e =>
                string.Equals(e.Id, input, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(exact.Id))
            {
                return exact.Id;
            }

            var partial = entries
                .Where(e => e.Id.Contains(input, StringComparison.OrdinalIgnoreCase) ||
                            e.Label.Contains(input, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (partial.Count == 1)
            {
                return partial[0].Id;
            }

            if (partial.Count > 1)
            {
                filter = input;
                page = 0;
                continue;
            }

            Console.WriteLine(Loc.T("cli.not_found"));
            Pause();
        }
    }

    private static bool HandlePager(string input, ref int page, int count, int pageSize)
    {
        if (input is "n" or "N")
        {
            if ((page + 1) * pageSize < count)
            {
                page++;
            }

            return true;
        }

        if (input is "p" or "P")
        {
            if (page > 0)
            {
                page--;
            }

            return true;
        }

        return false;
    }

    private static void WritePagerFooter(bool hasPages)
    {
        Console.WriteLine();
        if (hasPages)
        {
            Console.WriteLine("  " + Loc.T("cli.pager_keys"));
        }
        else
        {
            Console.WriteLine("  " + Loc.T("cli.cancel_key"));
        }

        Console.Write("> ");
    }

    /// <summary>Limpia la pantalla si hay consola de verdad (con la salida redirigida, Console.Clear lanza).</summary>
    private static void ClearScreen()
    {
        if (!Console.IsOutputRedirected)
        {
            Console.Clear();
        }
    }

    private static string ReadPrompt() => (Console.ReadLine() ?? "").Trim();

    private static bool TryResolveIndex(int oneBased, int count, out int zeroBased)
    {
        zeroBased = oneBased - 1;
        return zeroBased >= 0 && zeroBased < count;
    }

    private bool TryReadIndex(string raw, int count, out int zeroBased)
    {
        zeroBased = -1;
        var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int oneBased;
        if (parts.Length >= 2 && int.TryParse(parts[1], out oneBased))
        {
            // ok
        }
        else
        {
            Console.Write(Loc.T("cli.number_prompt"));
            if (!int.TryParse(Console.ReadLine(), out oneBased))
            {
                return false;
            }
        }

        if (!TryResolveIndex(oneBased, count, out zeroBased))
        {
            Console.WriteLine(Loc.T("cli.out_of_range"));
            Pause();
            return false;
        }

        return true;
    }

    private static bool AskYes(string question, bool defaultYes)
    {
        var hint = defaultYes ? Loc.T("cli.yes_no_default_yes") : Loc.T("cli.yes_no_default_no");
        Console.Write($"{question} ({hint}): ");
        var raw = (Console.ReadLine() ?? "").Trim();
        if (raw.Length == 0)
        {
            return defaultYes;
        }

        return raw.Equals("s", StringComparison.OrdinalIgnoreCase) ||
               raw.Equals("y", StringComparison.OrdinalIgnoreCase) ||
               raw.Equals("si", StringComparison.OrdinalIgnoreCase) ||
               raw.Equals("sí", StringComparison.OrdinalIgnoreCase) ||
               raw.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
               raw.Equals("sim", StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadOrDefault(string label, string current)
    {
        Console.Write(string.IsNullOrEmpty(current) ? $"  {label}: " : $"  {label} [{current}]: ");
        var input = Console.ReadLine();
        return string.IsNullOrWhiteSpace(input) ? current : input.Trim();
    }

    private void ReloadGifts()
    {
        try
        {
            _gifts.Reload(_giftsPath);
        }
        catch (Exception ex)
        {
            Console.WriteLine(Loc.T("cli.reload_failed", ex.Message));
        }
    }

    private static void OpenInNotepad(string path)
    {
        try
        {
            PlatformShell.OpenFile(path);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"{ex.Message}");
            Console.WriteLine(path);
        }
    }

    private static void Pause(string? message = null)
    {
        Console.WriteLine();
        Console.Write(message ?? Loc.T("cli.press_enter"));
        Console.ReadLine();
    }

    /// <summary>Menú [9]: elegir idioma (se aplica al momento y se recuerda).</summary>
    private static void ChooseLanguage()
    {
        Console.WriteLine();
        if (LanguagePrompt.Ask() is { } chosen)
        {
            LanguageStore.Choose(chosen);
        }
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..Math.Max(0, max - 3)] + "...";
}
