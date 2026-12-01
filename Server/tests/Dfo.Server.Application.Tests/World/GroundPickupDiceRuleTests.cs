using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Tests.World;

[Trait("Category", "Unit")]
public sealed class GroundPickupDiceRuleTests
{
    [Fact]
    public void Lower_initial_rolls_cannot_enter_a_tie_break()
    {
        CharacterId actor = new(1);
        CharacterId helper = new(2);
        CharacterId third = new(3);

        var result = new GroundPickupDiceRuleService().Draw(170200, actor, [actor, helper, third], seed: 79);

        Assert.Equal(helper, result.Winner);
        Assert.Equal(2, result.Rounds.Count);
        Assert.Equal([new GroundPickupRoll(actor, 100), new(helper, 100), new(third, 99)], result.Rounds[0]);
        Assert.Equal([new GroundPickupRoll(actor, 43), new(helper, 88)], result.Rounds[1]);
    }

    [Fact]
    public void A_single_eligible_member_rolls_and_can_score_one()
    {
        CharacterId actor = new(1);

        var result = new GroundPickupDiceRuleService().Draw(170200, actor, [actor], seed: 146);

        Assert.Equal(actor, result.Winner);
        Assert.Equal(new GroundPickupRoll(actor, 1), Assert.Single(Assert.Single(result.Rounds)));
    }
}
