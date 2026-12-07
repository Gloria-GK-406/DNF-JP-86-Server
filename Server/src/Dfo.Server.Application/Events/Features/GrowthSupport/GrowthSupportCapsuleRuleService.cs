using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportCapsuleRuleService(IExperienceRuleService experience)
{
    public ItemDeliveryGrant BoxReward { get; } = new(490000630, 1);

    public bool IsGuide(int npcId) => npcId == GrowthSupportEvent.Guide.Position.NpcId;

    public bool CanUseGuide(int townId, int areaId, CharacterActivity activity) =>
        townId == GrowthSupportEvent.Guide.TownId && areaId == GrowthSupportEvent.Guide.AreaId
        && (activity & (CharacterActivity.TradeAccepted | CharacterActivity.PrivateStall
            | CharacterActivity.ExpertStoreOfSession)) == 0;

    public bool IsEligible(CharacterProgressionState progress, int? hardcoreMode) =>
        progress.Level is >= 50 and <= 79 && hardcoreMode == 0;

    public MaterialCost WishCost(BusinessSlot slot) => new(slot, 490000631, 2);

    public ExperienceBreakdown? LevelUpReward(CharacterProgressionState progress)
    {
        const int levelUpPercent = 90;
        var scale = experience.CharacterScale();
        var floor = scale.ExperienceForLevel(progress.Level);
        var next = scale.ExperienceForLevel(checked((byte)(progress.Level + 1)));
        return ((long)progress.Experience - floor) * 100 >= (long)(next - floor) * levelUpPercent
            ? new(Base: checked(next - progress.Experience)) : null;
    }
}
