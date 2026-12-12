using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.QuestProgress;

namespace Dfo.Server.Protocol.Game.RoundTableEntrance;

internal sealed class RoundTableEntranceQuestOfferParticipant(IRoundTableDungeonDomainService roundTable,
    ICharacterDomainService characters, IQuestQueryDomainService quests) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken ct)
    {
        if (context is not ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged change }
            || change.EventId != RoundTableEntranceEvent.Definition.EventId || !roundTable.QuestPathEnabled)
            return [];

        var frame = await AvailableQuestProjection.ReadAsync(characters, quests, context.Session, ct).ConfigureAwait(false);
        return [new(ManagedEventClientAnchor.RefreshTail, [frame])];
    }
}
