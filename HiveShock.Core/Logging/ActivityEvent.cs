namespace HiveShock.Logging;

/// <summary>
/// Lo que el panel de actividad cuenta de una línea del registro: un tipo (que es también la clave de su texto,
/// <c>activity.&lt;Kind&gt;</c>) y los valores que van en sus huecos. El registro técnico sigue en español; este
/// evento es lo que cada interfaz traduce al idioma elegido, sin tener que leer el texto del registro.
/// </summary>
public sealed record ActivityEvent(string Kind, IReadOnlyList<object?> Args)
{
    /// <summary>Clave del texto en los archivos de idioma.</summary>
    public string TextKey => "activity." + Kind;

    /// <summary>La sesión ya está en marcha (conectado, en pruebas o anotando).</summary>
    public bool MarksSessionReady => Kind is Activity.TikTokLive or Activity.TwitchLive or Activity.TestReady or
        Activity.CaptureStarted;
}

/// <summary>Tipos de <see cref="ActivityEvent"/> y atajos para crearlos donde se registra la línea.</summary>
public static class Activity
{
    public const string Gift = "gift";
    public const string GiftCapped = "gift_capped";
    public const string GiftBelowMin = "gift_below_min";
    public const string GiftUnmapped = "gift_unmapped";
    public const string Captured = "captured";
    public const string Likes = "likes";
    public const string Follow = "follow";
    public const string FollowRepeat = "follow_repeat";
    public const string Share = "share";
    public const string Chat = "chat";
    public const string ChatWait = "chat_wait";
    public const string ChatFlood = "chat_flood";
    public const string Bits = "bits";
    public const string Reward = "reward";
    public const string RewardNoEffect = "reward_no_effect";
    public const string GoalProgress = "goal_progress";
    public const string GoalDone = "goal_done";
    public const string IgnoredBlocked = "ignored_blocked";
    public const string IgnoredPaused = "ignored_paused";
    public const string Blocked = "blocked";
    public const string Unblocked = "unblocked";
    public const string EffectsPaused = "effects_paused";
    public const string EffectsResumed = "effects_resumed";
    public const string DiscardedPaused = "discarded_paused";
    public const string DiscardedBusy = "discarded_busy";
    public const string TikTokConnecting = "tiktok_connecting";
    public const string TikTokLive = "tiktok_live";
    public const string TikTokDropped = "tiktok_dropped";
    public const string TikTokReconnecting = "tiktok_reconnecting";
    public const string TikTokEnded = "tiktok_ended";
    public const string TwitchConnecting = "twitch_connecting";
    public const string TwitchLive = "twitch_live";
    public const string TwitchDropped = "twitch_dropped";
    public const string TwitchAccount = "twitch_account";
    public const string TwitchSignedOut = "twitch_signed_out";
    public const string TwitchBitsPermission = "twitch_bits_permission";
    public const string TwitchRewardsRelogin = "twitch_rewards_relogin";
    public const string TwitchRedemptionFailed = "twitch_redemption_failed";
    public const string TwitchRewardToggleFailed = "twitch_reward_toggle_failed";
    public const string TwitchRewardsFailed = "twitch_rewards_failed";
    public const string TwitchRewardCreated = "twitch_reward_created";
    public const string TwitchPendingRedemptions = "twitch_pending_redemptions";
    public const string PointsRefunded = "points_refunded";
    public const string TestReady = "test_ready";
    public const string CaptureStarted = "capture_started";
    public const string Stopped = "stopped";
    public const string TestSent = "test_sent";
    public const string TestSkipped = "test_skipped";
    public const string TestOk = "test_ok";
    public const string DeathLives = "death_lives";
    public const string DeathCount = "death_count";
    public const string SaveDeleted = "save_deleted";
    public const string TikTokUserSaved = "tiktok_user_saved";
    public const string TwitchClientIdSaved = "twitch_client_id_saved";
    public const string GiftsSaved = "gifts_saved";
    public const string ProfileChanged = "profile_changed";
    public const string GiftAdded = "gift_added";
    public const string GiftAddedUnsaved = "gift_added_unsaved";
    public const string GiftExists = "gift_exists";

    public static ActivityEvent Of(string kind, params object?[] args) => new(kind, args);

    /// <summary>Un fallo de las recompensas de Twitch, según qué no se pudo hacer.</summary>
    public static ActivityEvent TwitchRewardsProblem(TwitchRewardsIssue issue) => Of(issue switch
    {
        TwitchRewardsIssue.Permission => TwitchRewardsRelogin,
        TwitchRewardsIssue.Redemption => TwitchRedemptionFailed,
        TwitchRewardsIssue.Toggle => TwitchRewardToggleFailed,
        _ => TwitchRewardsFailed,
    });
}

/// <summary>Qué falló con las recompensas de puntos de Twitch (para el panel de actividad).</summary>
public enum TwitchRewardsIssue
{
    Setup,
    Permission,
    Redemption,
    Toggle,
}
