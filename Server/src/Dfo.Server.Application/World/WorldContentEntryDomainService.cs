using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Quests;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class WorldContentEntryDomainService(WorldContentEntryRuleService rules,
    QuestOfferDomainService questOffers, RoundTableQuestPolicy roundTable, QuestRuleParticipants questRules) : IWorldContentEntryDomainService
{
    public async ValueTask<WorldContentEntryState> LoadAsync(WorldContentSubject subject, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var questSubject = subject with
        {
            RoundTableQuestsOpen = await roundTable.IsOpenAsync(ct).ConfigureAwait(false),
            RegisteredQuestOffers = await questRules.OffersAsync(subject.CharacterId, ct).ConfigureAwait(false)
        };
        var offers = await questOffers.ReadAvailableAsync(questSubject, ct).ConfigureAwait(false);
        return await rules.LoadAsync(subject, offers, ct).ConfigureAwait(false);
    }
}
