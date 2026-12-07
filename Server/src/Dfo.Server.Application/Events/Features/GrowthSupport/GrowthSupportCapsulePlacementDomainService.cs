using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportCapsulePlacementDomainService(GrowthSupportCapsulePlacementRuleService rules,
    IEventPersistence events, ICharacterQuestLogDomainService quests) : IDungeonPlacementRule
{
    public string Owner => "growth-support.capsule-baby";

    public async ValueTask<long?> ActiveRevisionAsync(DateTimeOffset at, CancellationToken cancellationToken)
    {
        var configuration = await events.ConfigurationAsync(GrowthSupportEvent.Definition.EventId, cancellationToken)
            .ConfigureAwait(false);
        return rules.ActiveRevision(configuration, at);
    }

    public async ValueTask<IReadOnlyList<DungeonPlacement>> PlanAsync(
        DungeonPlacementContext context, CancellationToken cancellationToken)
    {
        if (!rules.CanPlan(context.Layout, context.Participants.Count)) return [];

        var player = context.Participants[0];
        var log = quests.LogOf(player.AccountId, player.CharacterId);
        var carried = await log.FindCarriedAsync(GrowthSupportRescueRuleService.QuestId, cancellationToken).ConfigureAwait(false);
        return rules.Plan(context.Layout, carried?.TriggerValue);
    }
}
