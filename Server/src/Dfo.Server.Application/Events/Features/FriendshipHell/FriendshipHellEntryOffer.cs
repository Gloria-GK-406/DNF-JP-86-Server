using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

internal sealed class FriendshipHellEntryOffer(IEventManagementDomainService activities, FriendshipHellRuleService rules)
    : IHellEntryOfferSource
{
    public async ValueTask<HellEntryOffer?> OfferAsync(IReadOnlyList<DungeonRunParticipant> party, DateTimeOffset at,
        CancellationToken ct) =>
        await activities.IsOpenAsync<FriendshipHellEvent>(at, ct).ConfigureAwait(false) ? rules.Offer(party) : null;
}
