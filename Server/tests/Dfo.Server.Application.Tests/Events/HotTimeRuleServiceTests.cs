using System.Text.Json;
using Dfo.Server.Application.Events.Features.HotTime;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class HotTimeRuleServiceTests
{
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
        var rule = new HotTimeRuleService().Read(HotTimeEvent.Definition.InitialConfiguration with { State = frozen });

        Assert.Equal(new HotTimeAdvance(6, true, 4), rule.Advance(3, 3, false));
        Assert.Equal(new HotTimeAdvance(7, true, 0), rule.Advance(6, 2, true));
        Assert.Null(rule.Advance(7, 1, true));
        var atLimit = rule.State(true, 6, true);
        Assert.Equal((5, 100, 5), (atLimit.Stage, atLimit.ExperiencePercent, atLimit.AttributeStage));
        Assert.Equal(0, rule.State(true, 7, true).Stage);
        Assert.True(rule.State(false, 6, true).HasAttributeProgress);
    }
}
