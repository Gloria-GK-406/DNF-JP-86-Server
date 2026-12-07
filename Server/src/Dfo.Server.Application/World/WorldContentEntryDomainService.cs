using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Quests;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class WorldContentEntryDomainService(WorldContentEntryRuleService rules,
    QuestOfferDomainService questOffers, RoundTableQuestPolicy roundTable, GrowthSupportRescueQuest rescue) : IWorldContentEntryDomainService
{
    public async ValueTask<WorldContentEntryState> LoadAsync(WorldContentSubject subject, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var questSubject = subject with
        {
            RoundTableQuestsOpen = await roundTable.IsOpenAsync(ct).ConfigureAwait(false),
            GrowthSupportRescueAvailable = subject.CharacterId is { } character
                && await rescue.CanOfferAsync(character, ct).ConfigureAwait(false)
        };
        var offers = await questOffers.ReadAvailableAsync(questSubject, ct).ConfigureAwait(false);
        return await rules.LoadAsync(subject, offers, ct).ConfigureAwait(false);
    }
}
