using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events.Features.HotTime;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class HotTimeRuleServiceTests
{
    [Fact]
    public void Attribute_rule_selects_one_buff_and_reconciles_only_its_own_ids()
    {
        var rules = new HotTimeRuleService(new NoNativeContent());
        var layout = new DungeonLayout(1, 0, 1, 1, new(0, 0), new(0, 0), 1, 0,
            new Dictionary<MazeCell, DungeonCellDefinition>());
        var state = new HotTimePlayerState(3, 75, 3, true);

        var active = rules.AttributeBuffFor(state, isPvp: false, returningToTown: false, layout);
        Assert.Equal(29053, active.ActiveBuffId);
        Assert.Equal<int>([29051, 29052, 29054, 29055], active.RemovedBuffIds);

        var town = rules.AttributeBuffFor(state, isPvp: false, returningToTown: true, layout);
        Assert.Equal(0, town.ActiveBuffId);
        Assert.Equal<int>([29051, 29052, 29053, 29054, 29055], town.RemovedBuffIds);
        Assert.Equal(default, rules.AttributeBuffFor(state, isPvp: true, returningToTown: false, layout));
        Assert.Equal(default, rules.AttributeBuffFor(default, isPvp: false, returningToTown: false, layout));
        Assert.Equal(0, rules.AttributeBuffFor(state, isPvp: false, returningToTown: false, layout with { IsPractice = true }).ActiveBuffId);
    }

    [Fact]
    public void Frozen_rules_win_and_a_single_debit_recharges_each_crossed_stage_only_once()
    {
        var frozen = HotTimeRuleService.Configure(JsonSerializer.SerializeToElement(new
        {
            limit = 6,
            attributeBuffs = true,
            stages = Enumerable.Range(1, 5).Select(threshold => new
            {
                threshold, experiencePercent = threshold * 20, restore = threshold >= 4 ? 2 : 0,
            }),
        }));
        var rule = new HotTimeRuleService(new NoNativeContent())
            .Read(HotTimeEvent.Definition.InitialConfiguration with { State = frozen });

        Assert.Equal(new HotTimeAdvance(6, true, 4), rule.Advance(3, 3, false));
        Assert.Equal(new HotTimeAdvance(7, true, 0), rule.Advance(6, 2, true));
        Assert.Null(rule.Advance(7, 1, true));
        var atLimit = rule.State(true, 6, true);
        Assert.Equal((5, 100, 5), (atLimit.Stage, atLimit.ExperiencePercent, atLimit.AttributeStage));
        Assert.Equal(0, rule.State(true, 7, true).Stage);
        Assert.True(rule.State(false, 6, true).HasAttributeProgress);
    }

    private sealed class NoNativeContent : IHotTimeNativeContentSource
    {
        public bool Matches(IReadOnlyList<int> thresholds, IReadOnlyList<int> experiencePercents, int limit) => false;
    }
}
