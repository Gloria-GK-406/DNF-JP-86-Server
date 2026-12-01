namespace Dfo.Server.Abstractions.World;

/// <summary>Content identities frozen for the gate when an ordinary ancient dungeon is selected.</summary>
public sealed record AncientGateEntryPlan(int VariantDungeonId, int GuardianMapId, int GuardianMonsterCode);

public interface IAncientGateRuleService
{
    bool IsVariant(int dungeonId);
    AncientGateEntryPlan? PlanFor(DungeonLayout layout, DungeonEntryFacts facts, int participantCount);
    bool ShouldEncounter(decimal interest, int seed);
    bool IsGuardian(DungeonLayout layout, int mapId, int monsterCode);
}
