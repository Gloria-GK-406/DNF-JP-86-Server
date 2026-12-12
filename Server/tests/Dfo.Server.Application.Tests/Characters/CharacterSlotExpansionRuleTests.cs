using Dfo.Server.Application.Characters;

namespace Dfo.Server.Application.Tests.Characters;

[Trait("Category", "Unit")]
public sealed class CharacterSlotExpansionRuleTests
{
    // Only the slot bounds are exercised; the archive-backed collaborators are never reached.
    private static readonly CharacterCreationRuleService Rules = new(null!, null!, null!);

    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(0, 8, true)]
    [InlineData(7, 1, true)]
    [InlineData(0, 9, false)]
    [InlineData(7, 2, false)]
    [InlineData(8, 1, false)]
    [InlineData(0, 0, false)]
    [InlineData(-1, 1, false)]
    public void Expansions_stop_at_forty_slots(int extra, int count, bool allowed) =>
        Assert.Equal(allowed, Rules.CanExpandSlots(extra, count));
}
