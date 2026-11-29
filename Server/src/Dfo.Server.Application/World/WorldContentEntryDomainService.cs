using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Quests;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class WorldContentEntryDomainService(WorldContentEntryRuleService rules,
    QuestOfferDomainService questOffers) : IWorldContentEntryDomainService
{
    public async ValueTask<WorldContentEntryState> LoadAsync(WorldContentSubject subject, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var offers = await questOffers.ReadAvailableAsync(subject, ct).ConfigureAwait(false);
        return await rules.LoadAsync(subject, offers, ct).ConfigureAwait(false);
    }
}
