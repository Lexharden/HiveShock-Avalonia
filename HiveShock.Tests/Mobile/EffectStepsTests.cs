using System.Collections.ObjectModel;
using System.Text.Json;
using HiveShock.Configuration;
using HiveShock.Mobile.ViewModels;

namespace HiveShock.Tests.Mobile;

/// <summary>
/// Editor de varios efectos del móvil: lo que se ve en la lista es lo que se guarda (la lista del modelo, en orden,
/// con sus esperas y parámetros) y nunca pasa del máximo de efectos por plan.
/// </summary>
public sealed class EffectStepsTests
{
    private sealed class FakeEffects : IEffectSource
    {
        public FakeEffects()
        {
            var map = new Dictionary<string, Dictionary<string, JsonElement>>();
            foreach (var (id, json) in new[]
                     {
                         ("heal", """{ "action": "heal", "_params": { "amount": { "label": "Corazones", "unit": "hearts", "scale": 4, "min": 1, "max": 20 } } }"""),
                         ("jump", """{ "action": "jump" }"""),
                         ("spawn", """{ "action": "spawn", "_params": { "count": { "label": "Cuántos", "min": 1, "max": 10 } } }"""),
                     })
            {
                map[id] = JsonDocument.Parse(json).RootElement.EnumerateObject()
                    .ToDictionary(p => p.Name, p => p.Value.Clone());
                Effects.Add(new EffectItem { Id = id, Display = id });
            }

            Catalog = new EffectCatalog(map);
        }

        public ObservableCollection<EffectItem> Effects { get; } = [];
        public EffectCatalog Catalog { get; }
        public bool EffectExists(string effectId) => Effects.Any(e => e.Id == effectId);
        public string DefaultEffectId() => "heal";
    }

    [Fact]
    public void Add_move_and_remove_edit_the_model_list_in_order()
    {
        var model = new List<EditableGiftStep> { new() { Effect = "jump" } };
        var list = new EffectStepList(model, new FakeEffects());
        var changes = 0;
        list.Changed += () => changes++;

        list.AddCommand.Execute(null);
        Assert.Equal(["jump", "heal"], model.Select(s => s.Effect));
        Assert.Equal([2, 3], list.Rows.Select(r => r.Number));

        list.Rows[1].MoveUpCommand.Execute(null);
        Assert.Equal(["heal", "jump"], model.Select(s => s.Effect));
        Assert.False(list.Rows[0].CanMoveUp);
        Assert.False(list.Rows[1].CanMoveDown);

        list.Rows[0].RemoveCommand.Execute(null);
        Assert.Equal(["jump"], model.Select(s => s.Effect));
        Assert.Equal(3, changes);
    }

    [Fact]
    public void Never_exceeds_the_plan_limit()
    {
        var model = new List<EditableGiftStep>();
        var list = new EffectStepList(model, new FakeEffects());

        for (var i = 0; i < EffectPlan.MaxSteps + 5; i++)
        {
            list.AddCommand.Execute(null);
        }

        Assert.Equal(EffectPlan.MaxSteps - 1, model.Count); // + el principal = el máximo
        Assert.False(list.CanAdd);
    }

    [Fact]
    public void Delay_is_clamped_and_bad_text_means_no_wait()
    {
        var model = new List<EditableGiftStep> { new() { Effect = "jump" } };
        var row = new EffectStepList(model, new FakeEffects()).Rows[0];

        row.DelayText = "2,5";
        Assert.Equal(2.5, model[0].DelaySec);

        row.DelayText = "99999";
        Assert.Equal(EffectPlan.MaxDelaySec, model[0].DelaySec);

        row.DelayText = "abc";
        Assert.Equal(0, model[0].DelaySec);
    }

    [Fact]
    public void Params_follow_the_effect_and_stale_ones_are_dropped()
    {
        var model = new List<EditableGiftStep> { new() { Effect = "heal" } };
        var row = new EffectStepList(model, new FakeEffects()).Rows[0];

        Assert.True(row.HasParams);
        row.ParamFields[0].ValueText = "3"; // 3 corazones = 12 en el juego (scale 4)
        Assert.Equal(12, model[0].Params["amount"]);

        row.ParamFields[0].ValueText = "x";
        Assert.True(row.ParamFields[0].IsInvalid);
        Assert.Equal(12, model[0].Params["amount"]); // un texto malo no borra el valor

        row.Effect = "spawn";
        Assert.False(model[0].Params.ContainsKey("amount"));
        Assert.Equal("Cuántos", row.ParamFields.Single().Label);

        row.ParamFields[0].ValueText = "";
        Assert.Empty(model[0].Params); // vacío = el del juego
    }

    [Fact]
    public void Null_from_the_dropdown_does_not_wipe_the_effect_and_missing_ones_are_flagged()
    {
        var model = new List<EditableGiftStep> { new() { Effect = "jump" }, new() { Effect = "old_effect" } };
        var list = new EffectStepList(model, new FakeEffects());

        list.Rows[0].Effect = null!;
        Assert.Equal("jump", model[0].Effect);
        Assert.False(list.Rows[0].EffectMissing);
        Assert.True(list.Rows[1].EffectMissing);
        Assert.True(list.AnyMissing);
    }

    [Fact]
    public void List_rows_edit_their_own_extra_steps_and_report_changes()
    {
        var row = new ChatMapRow { Word = "saltar", Effect = "jump", MoreSteps = [new() { Effect = "heal" }] };
        var changes = 0;
        row.StepsChanged += () => changes++;

        row.AttachSteps(new FakeEffects());
        row.AttachSteps(new FakeEffects()); // una sola vez
        Assert.Single(row.Steps!.Rows);

        row.Steps.AddCommand.Execute(null);
        Assert.Equal(2, row.MoreSteps.Count);
        Assert.Equal(1, changes);
        Assert.Equal(2, row.Steps.Rows.Count);
    }

    [Fact]
    public void Expander_label_counts_the_extra_effects_and_toggles()
    {
        var list = new EffectStepList([], new FakeEffects());
        var empty = list.Label;

        list.AddCommand.Execute(null);
        Assert.NotEqual(empty, list.Label);
        Assert.Contains("1", list.Label);

        Assert.False(list.IsOpen);
        list.ToggleCommand.Execute(null);
        Assert.True(list.IsOpen);
    }

    [Fact]
    public void A_gift_with_extra_steps_plans_all_of_them_in_order()
    {
        var gift = new EditableGift { Gift = "Rose", Effect = "heal" };
        var list = new EffectStepList(gift.MoreSteps, new FakeEffects());
        list.AddCommand.Execute(null);
        list.Rows[0].Effect = "jump";
        list.Rows[0].DelayText = "1";

        var plan = gift.ToPlan();

        Assert.Equal(["heal", "jump"], plan.Steps.Select(s => s.EffectId));
    }
}
