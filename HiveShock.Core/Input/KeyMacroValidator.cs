using HiveShock.Localization;

namespace HiveShock.Input;

public static class KeyMacroValidator
{
    public const int MaxRepeat = 200;
    public const int MaxHoldMs = 30_000;
    public const int TapMs = 50;

    /// <summary>Lista vacía = válida.</summary>
    public static IReadOnlyList<string> Validate(KeyMacro macro)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(macro.Id))
        {
            errors.Add(Loc.T("macro_error.no_id"));
        }

        if (macro.Steps.Count == 0)
        {
            errors.Add(Loc.T("macro_error.no_steps"));
        }

        var ctrl = false;
        var alt = false;
        for (var i = 0; i < macro.Steps.Count; i++)
        {
            var s = macro.Steps[i];
            var n = i + 1;
            if (!GameKeys.TryGet(s.Key, out _))
            {
                errors.Add(Loc.T("macro_error.unknown_key", n, s.Key));
                continue;
            }

            if (s.Repeat is < 1 or > MaxRepeat)
            {
                errors.Add(Loc.T("macro_error.repeat_range", n, MaxRepeat));
            }

            if (s.Action == KeyAction.Hold && s.HoldMs is < 1 or > MaxHoldMs)
            {
                errors.Add(Loc.T("macro_error.hold_range", n, MaxHoldMs));
            }

            if (s.DelayAfterMs < 0 || s.JitterPercent is < 0 or > 100)
            {
                errors.Add(Loc.T("macro_error.wait_range", n));
            }

            var key = s.Key.Trim();
            if (s.Action != KeyAction.Up)
            {
                if (key.StartsWith("Ctrl", StringComparison.OrdinalIgnoreCase) ||
                    key.StartsWith("RCtrl", StringComparison.OrdinalIgnoreCase))
                {
                    ctrl = true;
                }

                if (key.Equals("Alt", StringComparison.OrdinalIgnoreCase) ||
                    key.Equals("RAlt", StringComparison.OrdinalIgnoreCase))
                {
                    alt = true;
                }
            }
            else
            {
                if (key.EndsWith("Ctrl", StringComparison.OrdinalIgnoreCase))
                {
                    ctrl = false;
                }

                if (key.EndsWith("Alt", StringComparison.OrdinalIgnoreCase))
                {
                    alt = false;
                }
            }

            if (!macro.AllowDangerous && IsDangerous(key, ctrl, alt))
            {
                errors.Add(Loc.T("macro_error.blocked_combo", n, key));
            }
        }

        if (!string.IsNullOrWhiteSpace(macro.Hotkey) && !HotkeyCombo.TryParse(macro.Hotkey, out _))
        {
            errors.Add(Loc.T("macro_error.bad_hotkey", macro.Hotkey));
        }

        var total = EstimateTotalMs(macro);
        if (total > macro.MaxTotalMs)
        {
            errors.Add(Loc.T("macro_error.too_long", total, macro.MaxTotalMs));
        }

        return errors;
    }

    public static long EstimateTotalMs(KeyMacro macro)
    {
        long total = 0;
        foreach (var s in macro.Steps)
        {
            var hold = s.Action switch
            {
                KeyAction.Tap => TapMs,
                KeyAction.Hold => Math.Max(0, s.HoldMs),
                _ => 0,
            };
            total += (hold + Math.Max(0, s.DelayAfterMs)) * (long)Math.Clamp(s.Repeat, 1, MaxRepeat);
        }

        return total;
    }

    private static bool IsDangerous(string key, bool ctrl, bool alt) =>
        key.Equals("Win", StringComparison.OrdinalIgnoreCase) ||
        (alt && (key.Equals("F4", StringComparison.OrdinalIgnoreCase) ||
                 key.Equals("Tab", StringComparison.OrdinalIgnoreCase) ||
                 key.Equals("Esc", StringComparison.OrdinalIgnoreCase))) ||
        (ctrl && alt && key.Equals("Del", StringComparison.OrdinalIgnoreCase)) ||
        (ctrl && key.Equals("Esc", StringComparison.OrdinalIgnoreCase));
}
