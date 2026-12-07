using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

internal sealed record GrowthSupportPlacementTestOptions(int DungeonId, int MapId, int X, int Y);

internal sealed class GrowthSupportCapsulePlacementRule(
    GrowthSupportPlacementTestOptions options,
    IEventPersistence events,
    IEventPeriodRuleService periods,
    ICharacterQuestLogDomainService quests) : IDungeonPlacementRule
{
    public string Owner => "growth-support.capsule-baby";

    public async ValueTask<long?> ActiveRevisionAsync(DateTimeOffset at, CancellationToken cancellationToken)
    {
        var configuration = await events.ConfigurationAsync(GrowthSupportEvent.Definition.EventId, cancellationToken)
            .ConfigureAwait(false);
        return periods.IsActive(configuration, at) ? configuration!.Revision : null;
    }

    public async ValueTask<IReadOnlyList<DungeonPlacement>> PlanAsync(
        DungeonPlacementContext context, CancellationToken cancellationToken)
    {
        var layout = context.Layout;
        if (layout.DungeonId != options.DungeonId || layout.Mode.Kind != DungeonRunKind.Ordinary
            || layout.IsPractice || context.Participants.Count != 1)
            return [];

        var player = context.Participants[0];
        var log = quests.LogOf(player.AccountId, player.CharacterId);
        if (await log.FindCarriedAsync(GrowthSupportRescueQuest.QuestId, cancellationToken).ConfigureAwait(false)
            is not { TriggerValue: > 0 })
            return [];

        var spawn = new DungeonObjectSpawn(layout.StartCell, options.X, options.Y, GrowthSupportRescueQuest.ObjectCode,
            Team: 100, SpawnMode: 1, Regenerate: false);
        return [new DungeonPlacement.Breakable(spawn, options.MapId > 0 ? options.MapId : null)];
    }
}
