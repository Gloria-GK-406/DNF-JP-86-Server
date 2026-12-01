using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class AncientGateRuleService : IAncientGateRuleService
{
    public bool IsVariant(int dungeonId) => AncientGateRules.IsVariant(dungeonId);

    public AncientGateEntryPlan? PlanFor(DungeonLayout layout, DungeonEntryFacts facts, int participantCount)
    {
        if (facts.IsPractice || facts.Intent.Kind is not (DungeonEntryIntentKind.Interactive or DungeonEntryIntentKind.OrdinaryRechallenge)
            || !AncientGateRules.Eligible(layout, participantCount))
            return null;

        return AncientGateRules.PlanFor(layout.DungeonId);
    }

    public bool ShouldEncounter(decimal interest, int seed)
    {
        var chance = ChancePercent(interest);
        return chance > 0 && new Random(seed).Next(1, 101) <= chance;
    }

    internal static int ChancePercent(decimal interest) => interest < 83 ? 0 : (int)interest;

    public bool IsGuardian(DungeonLayout layout, int mapId, int monsterCode) =>
        !layout.IsPractice && layout.Mode is DungeonRunMode.AncientGate { Plan: var plan }
        && plan.GuardianMapId == mapId && plan.GuardianMonsterCode == monsterCode;
}
