using HiveShock.Configuration;
using HiveShock.Logging;
using HiveShock.Localization;

namespace HiveShock.Hosting;

/// <summary>Pruebas desde la interfaz (regalos, metas, efectos sueltos) y acciones directas sobre el juego.</summary>
public sealed partial class BridgeRuntime
{
    public void ResetDeathCounter() => DeathCounter.Reset();

    public Task SimulateGoalAsync(string goalId, int units = 1, CancellationToken ct = default)
    {
        var snap = Goals.Snapshots().FirstOrDefault(g =>
            string.Equals(g.Id, goalId, StringComparison.OrdinalIgnoreCase));
        if (snap == null)
        {
            throw new InvalidOperationException(Loc.T("error.goal_not_found"));
        }

        var key = snap.Keys.FirstOrDefault() ?? snap.Label;
        var tick = Goals.Contribute(key, key, Math.Max(1, units));
        if (tick == null)
        {
            return Task.CompletedTask;
        }

        BridgeLog.Info($"Meta {tick.Label} {tick.Count}/{tick.Need} (prueba +{tick.Added})", Activity.Of(Activity.GoalProgress, tick.Label, tick.Count, tick.Need));
        if (!tick.Fired || string.IsNullOrWhiteSpace(tick.Effect))
        {
            return Task.CompletedTask;
        }

        BridgeLog.Info($"Meta {tick.Label} -> {tick.Plan.Describe()}", Activity.Of(Activity.GoalDone, tick.Label, tick.Plan.Describe()));
        return RunPlanForTestAsync(tick.Plan, "Test", "meta", ct);
    }

    /// <summary>Lanza los efectos de un plan en una prueba: respeta las esperas y usa macros, sistema o el juego.</summary>
    private async Task RunPlanForTestAsync(EffectPlan plan, string tester, string tag, CancellationToken ct)
    {
        foreach (var step in plan.Steps)
        {
            if (step.DelayMs > 0)
            {
                await Task.Delay(step.DelayMs, ct).ConfigureAwait(false);
            }

            if (TryRunMacro(step.EffectId, tester, tag) || TryRunSystemEffect(step.EffectId, tester, tag))
            {
                continue;
            }

            var cmd = _effects.Resolve(step.EffectId, tester, step.Params)
                      ?? throw new InvalidOperationException(Loc.T("error.unknown_effect", step.EffectId));
            await _gameClient.SendAsync(cmd, ct).ConfigureAwait(false);
            BridgeLog.Info($"OK prueba {step.EffectId} ({tag})", Activity.Of(Activity.TestOk, step.EffectId));
        }
    }

    public Task DeleteSaveAsync(CancellationToken ct = default)
    {
        if (!_profile.Info.SupportsDeleteSave)
        {
            throw new InvalidOperationException(
                Loc.T("error.no_delete_save", _profile.DisplayName));
        }

        return _gameClient.SendActionAsync("delete_save", ct);
    }

    public Task RescueAsync(CancellationToken ct = default)
    {
        if (!_profile.Info.SupportsRescue)
        {
            throw new InvalidOperationException(
                Loc.T("error.no_rescue", _profile.DisplayName));
        }

        return _gameClient.SendActionAsync("rescue", ct);
    }

    /// <summary>Dispara el efecto de un mapeo (respeta Mín x / Cada uno / singleton ×1).</summary>
    public async Task TestGiftAsync(
        EditableGift gift,
        int comboCount = 1,
        string testerName = "Test",
        CancellationToken ct = default)
    {
        if (gift == null)
        {
            throw new ArgumentException(Loc.T("error.gift_no_effect"));
        }

        var repeat = Math.Max(1, comboCount);
        Overlay.Alert("gift", testerName, gift.Gift, repeat, gift.Id);
        var tick = Goals.Contribute(gift.Gift, gift.Id, repeat);
        if (tick != null)
        {
            BridgeLog.Info($"Meta {tick.Label} {tick.Count}/{tick.Need} ({testerName} +{tick.Added})", Activity.Of(Activity.GoalProgress, tick.Label, tick.Count, tick.Need));
            if (tick.Fired && !tick.Plan.IsEmpty)
            {
                BridgeLog.Info($"Meta {tick.Label} -> {tick.Plan.Describe()}", Activity.Of(Activity.GoalDone, tick.Label, tick.Plan.Describe()));
                await RunPlanForTestAsync(tick.Plan, testerName, "meta", ct).ConfigureAwait(false);
            }

            if (!tick.AlsoInstant)
            {
                Overlay.Notify(gift.Gift, gift.Id);
                return;
            }
        }

        if (string.IsNullOrWhiteSpace(gift.Effect))
        {
            throw new ArgumentException(Loc.T("error.gift_no_effect"));
        }

        var plan = gift.ToPlan();
        foreach (var step in plan.Steps)
        {
            if (!_effects.Contains(step.EffectId))
            {
                throw new ArgumentException(Loc.T("error.unknown_effect", step.EffectId));
            }
        }

        var minCount = Math.Max(1, gift.MinCount);
        if (repeat < minCount)
        {
            BridgeLog.Info($"Prueba omitida: x{repeat} < Mín x{minCount} ({gift.Gift})", Activity.Of(Activity.TestSkipped, gift.Gift, minCount));
            return;
        }

        bool OnlyOnce(EffectStep step) =>
            _effects.IsSingletonEffect(step.EffectId) || SystemEffectIds.IsSystemEffect(step.EffectId);

        var allOnce = plan.Steps.All(OnlyOnce);
        var times = allOnce ? 1 : (gift.Each ? Math.Min(repeat, 100) : 1);

        BridgeLog.Info(
            $"Prueba {gift.Gift} x{repeat} → {plan.Describe()} " +
            $"({(allOnce ? "1 vez (singleton)" : gift.Each ? $"x{times} cada uno" : "1 vez")})", Activity.Of(Activity.TestSent, gift.Gift, repeat));

        for (var i = 0; i < times; i++)
        {
            foreach (var step in plan.Steps)
            {
                if (i > 0 && OnlyOnce(step))
                {
                    continue;
                }

                if (step.DelayMs > 0)
                {
                    await Task.Delay(step.DelayMs, ct).ConfigureAwait(false);
                }

                if (TryRunMacro(step.EffectId, testerName, "prueba") || TryRunSystemEffect(step.EffectId, testerName, "prueba"))
                {
                    continue;
                }

                var cmd = _effects.Resolve(step.EffectId, testerName, step.Params);
                if (cmd is null)
                {
                    throw new InvalidOperationException(Loc.T("error.effect_unresolved", step.EffectId));
                }

                await _gameClient.SendAsync(cmd, ct).ConfigureAwait(false);
                BridgeLog.Info($"OK prueba {step.EffectId} ({i + 1}/{times})", Activity.Of(Activity.TestOk, step.EffectId));
            }
        }

        Overlay.Notify(gift.Gift, gift.Id);
    }

    public Task SendEffectAsync(string effectId, string testerName = "Test", CancellationToken ct = default)
    {
        if (TryRunMacro(effectId, testerName, "prueba"))
        {
            return Task.CompletedTask;
        }

        var cmd = _effects.Resolve(effectId, testerName)
                  ?? throw new InvalidOperationException(Loc.T("error.unknown_effect", effectId));
        return _gameClient.SendAsync(cmd, ct);
    }
}
