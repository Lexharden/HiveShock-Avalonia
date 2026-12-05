using HiveShock.Configuration;

namespace HiveShock.Tests.Configuration;

public class ShippedProfilesTests
{
    private static string ProfilesDirectory()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "config", "profiles");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("No se encontró config/profiles subiendo desde el directorio de pruebas.");
    }

    public static TheoryData<string> ProfileFolders()
    {
        var data = new TheoryData<string>();
        foreach (var dir in Directory.GetDirectories(ProfilesDirectory()).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            data.Add(Path.GetFileName(dir));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ProfileFolders))]
    public void Shipped_profile_loads_and_only_maps_effects_that_exist(string folder)
    {
        var profile = ProfileStore.LoadFromDirectory(Path.Combine(ProfilesDirectory(), folder));
        Assert.Equal(folder, profile.Id);
        Assert.Equal("json-line", profile.Info.Protocol);

        var effects = EffectCatalog.Load(profile.EffectsPath, profile.Info);
        Assert.NotEmpty(effects.Ids);

        var gifts = new GiftFileEditor(profile.GiftsPath);
        gifts.Load();

        var mapped = gifts.Gifts.Select(g => g.Effect)
            .Append(gifts.LikesEffect)
            .Append(gifts.FollowEffect)
            .Append(gifts.ShareEffect)
            .Where(e => !string.IsNullOrWhiteSpace(e));

        foreach (var effect in mapped)
        {
            Assert.True(effects.Contains(effect), $"{folder}: el regalo/evento apunta a «{effect}», que no existe en effects.json.");
        }

        // Los efectos resueltos deben llevar siempre "action": es lo único que entiende el juego.
        foreach (var id in effects.Ids)
        {
            var cmd = effects.Resolve(id, "tester");
            Assert.NotNull(cmd);
            Assert.True(cmd!.ContainsKey("action"), $"{folder}: «{id}» no define action.");
        }
    }

    [Fact]
    public void Resident_evil_3_profile_sends_the_spawn_parameters_the_game_reads()
    {
        var profile = ProfileStore.LoadFromDirectory(Path.Combine(ProfilesDirectory(), "resident-evil-3"));
        Assert.Equal(43000, profile.Info.GamePort);
        Assert.Equal(43002, profile.Info.EventPort);

        var effects = EffectCatalog.Load(profile.EffectsPath, profile.Info);
        Assert.All(profile.Info.EnemyEffects, id => Assert.True(effects.Contains(id), $"enemyEffects lista «{id}», que no existe en effects.json."));
        Assert.Contains("spawn_nemesis", profile.Info.SingletonEffects);

        // El módulo del juego (src/hiveshock/hs_bridge.c) lee count, difficulty, priority y cooldown de la línea.
        var horde = effects.Resolve("spawn_zombie_horde", "tester")!;
        Assert.Equal("spawn_zombie_horde", horde["action"]?.ToString());
        foreach (var key in new[] { "count", "difficulty", "priority", "cooldown" })
        {
            Assert.True(horde.ContainsKey(key), $"spawn_zombie_horde no envía «{key}».");
        }
    }

    [Fact]
    public void Banjo_kazooie_profile_listens_on_the_standard_ports_and_reports_deaths()
    {
        var profile = ProfileStore.LoadFromDirectory(Path.Combine(ProfilesDirectory(), "banjo-kazooie"));
        Assert.Equal(43000, profile.Info.GamePort);
        Assert.Equal(43002, profile.Info.EventPort);
        Assert.True(profile.Info.SupportsDeathEvents);

        var effects = EffectCatalog.Load(profile.EffectsPath, profile.Info);
        Assert.All(profile.Info.EnemyEffects, id => Assert.True(effects.Contains(id), $"enemyEffects lista «{id}», que no existe en effects.json."));
    }

    // Acciones que acepta SpaghettiKart (src/port/hiveshock/HiveShockEffects.cpp, kActions, más clear_queue).
    // El juego rechaza cualquier otra.
    private static readonly HashSet<string> SpaghettiKartActions =
    [
        "item_random", "item_mushroom", "item_triple_mushroom", "item_super_mushroom", "item_star", "item_boo",
        "item_thunderbolt", "item_banana", "item_banana_bunch", "item_fake_box", "item_green_shell",
        "item_triple_green_shell", "item_red_shell", "item_triple_red_shell", "item_blue_shell", "item_steal", "item_use",
        "boost", "star", "ghost", "turbo", "giant", "bananas", "fake_boxes", "green_shells", "red_shell", "blue_shell",
        "bomb_karts", "clear_traps", "slip", "spinout", "tumble", "explode", "lightning", "squish", "launch", "lakitu",
        "invert", "drunk", "stall", "full_throttle", "hops", "slow", "mini",
        "rivals_boost", "rivals_star", "rivals_spinout", "rivals_lightning", "clear_queue",
    ];

    [Fact]
    public void Mario_kart_64_profile_only_sends_actions_that_spaghettikart_knows()
    {
        var profile = ProfileStore.LoadFromDirectory(Path.Combine(ProfilesDirectory(), "mario-kart-64"));
        Assert.Equal(43000, profile.Info.GamePort);
        Assert.Equal(43002, profile.Info.EventPort);
        Assert.True(profile.Info.SupportsDeathEvents);

        var effects = EffectCatalog.Load(profile.EffectsPath, profile.Info);
        foreach (var id in effects.Ids)
        {
            var action = effects.Resolve(id, "tester")!["action"]?.ToString();
            Assert.True(action != null && SpaghettiKartActions.Contains(action), $"«{id}» envía «{action}», que SpaghettiKart no conoce.");
        }
    }

    // Acciones que acepta el port de Resident Evil (src/game/hiveshock/HiveShockEffects.cpp, hs_apply, y HiveShockPlayer.cpp).
    // El juego ignora cualquier otra.
    private static readonly HashSet<string> ResidentEvilActions =
    [
        "spawn_zombie_tank", "spawn_dog_elite", "spawn_hunter_elite",
        "spawn_chimera", "spawn_giant_spider", "spawn_tyrant", "show_score",
        "test", "heal", "heal_full", "damage", "danger", "kill", "poison", "poison_lethal", "cure",
        "shake", "message", "restart", "delete_save",
        "auto_walk", "blackout", "clear_enemies", "disarm", "empty_clip", "fake_death",
        "give_ammo", "give_herb", "give_ink", "give_magnum", "give_rocket", "give_serum",
        "give_spray", "infinite_ammo", "invert_controls", "invincible", "knife_only", "scare_sound",
        "shuffle_items", "spawn_crow", "spawn_dog", "spawn_hunter", "spawn_spider", "spawn_wasp",
        "spawn_zombie", "steal_item", "stun", "turn_around",
    ];

    [Fact]
    public void Resident_evil_1_profile_only_sends_actions_that_the_port_knows()
    {
        var profile = ProfileStore.LoadFromDirectory(Path.Combine(ProfilesDirectory(), "resident-evil-1"));
        Assert.Equal(43000, profile.Info.GamePort);
        Assert.Equal(43002, profile.Info.EventPort);
        Assert.True(profile.Info.SupportsDeathEvents);

        var effects = EffectCatalog.Load(profile.EffectsPath, profile.Info);
        foreach (var id in effects.Ids)
        {
            var action = effects.Resolve(id, "tester")!["action"]?.ToString();
            Assert.True(action != null && ResidentEvilActions.Contains(action), $"«{id}» envía «{action}», que el port de Resident Evil no conoce.");
            // Describe mira primero la etiqueta de la acción: varios efectos comparten acción (sonidos, carteles).
            Assert.Equal(profile.Info.Labels[id], effects.Describe(id));
        }

        var names = effects.Ids.Select(effects.Describe).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    // Acciones que acepta Starship (src/port/hiveshock/HiveShockEffects.cpp, kActions, más clear_queue).
    // El juego rechaza cualquier otra.
    private static readonly HashSet<string> StarshipActions =
    [
        "heal", "full_heal", "bombs", "extra_life", "laser_up", "repair_wings",
        "heal_team", "score_bonus", "invincible", "infinite_boost", "rapid_fire", "damage",
        "break_wing", "laser_down", "steal_bombs", "drain_boost", "steal_score", "invert",
        "drunk", "no_fire", "no_boost", "no_bombs", "turbo", "brakes",
        "shake", "hide_hud", "cockpit", "blackout", "missiles", "silver_rings",
        "gold_rings", "bomb_items", "supplies", "fighters", "clear_enemies", "hurt_team",
        "down_teammate", "insta_kill", "clear_queue",
    ];

    [Fact]
    public void Star_fox_64_profile_only_sends_actions_that_starship_knows()
    {
        var profile = ProfileStore.LoadFromDirectory(Path.Combine(ProfilesDirectory(), "star-fox-64"));
        Assert.Equal(43000, profile.Info.GamePort);
        Assert.Equal(43002, profile.Info.EventPort);
        Assert.True(profile.Info.SupportsDeathEvents);

        var effects = EffectCatalog.Load(profile.EffectsPath, profile.Info);
        foreach (var id in effects.Ids)
        {
            var action = effects.Resolve(id, "tester")!["action"]?.ToString();
            Assert.True(action != null && StarshipActions.Contains(action), $"«{id}» envía «{action}», que Starship no conoce.");
        }
    }
}
