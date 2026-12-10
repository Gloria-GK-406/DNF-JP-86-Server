using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class DungeonSettlementRuleService
    : IDungeonSettlementRuleService
{
    public bool CompletesEntranceCondition(DungeonEntrancePlan plan, IReadOnlyCollection<DungeonEntranceKill> earlierKills,
        DungeonEntranceKill kill) =>
        DungeonEntranceConditionRules.IsCompletedBy(plan, earlierKills, kill);

    public bool IsEntranceConditionMet(DungeonEntrancePlan plan, IReadOnlyCollection<DungeonEntranceKill> kills) =>
        DungeonEntranceConditionRules.AreMet(plan, kills);

    public bool AreClearConditionsMet(IReadOnlyList<Dfo.Server.Abstractions.Content.DungeonClearCondition> conditions,
        DungeonClearConditionFacts facts) =>
        DungeonClearConditionRules.AreMet(conditions, facts);

    public decimal? AncientGateInterestGain(DungeonLayout layout, PartyKeyKind partyKind, int participantCount) =>
        AncientGateRules.ClearGain(layout, partyKind, participantCount);

    public bool CanEarnHellInterest(DungeonLayout layout, DungeonDifficulty difficulty, int participantCount) =>
        layout.Mode.Kind is (DungeonRunKind.Ordinary or DungeonRunKind.AncientGate or DungeonRunKind.SeaChase) && !layout.IsPractice && layout.ConsumesFatigue
        && layout.BasisLevel >= RandomHellRules.MinimumDungeonLevel
        && RandomHellRules.Supports(layout.DungeonId, participantCount) && Enum.IsDefined(difficulty);

    public decimal HellInterestGain(byte basisLevel, DungeonDifficulty difficulty, IReadOnlyList<byte> participantLevels) =>
        RandomHellRules.ClearGain(basisLevel, participantLevels.Max(), difficulty, participantLevels.Count);

    public ValueTask<DungeonSettlementRules> ForAsync(
        AccountId accountId,
        CharacterId characterId,
        DungeonRunState run,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        return ValueTask.FromResult(new DungeonSettlementRules(
            run.ClearOpen, run.Layout.Purpose.IsQuestLinked));
    }
}
