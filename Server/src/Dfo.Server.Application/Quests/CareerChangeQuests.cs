using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Quests;

internal sealed class CareerChangeQuests(ICharacterQuestLogDomainService logs, IQuestAvailabilityRuleService rules,
    ISeekingQuestProgressDomainService seeking)
{
    public async ValueTask<IReadOnlySet<int>?> PrepareAsync(SelectedSessionIdentity session, CharacterCareer before,
        CharacterCareer after, CancellationToken ct)
    {
        var log = logs.LogOf(session.AccountId, session.CharacterId);
        var active = await log.CarriedAsync(ct).ConfigureAwait(false);
        var tracked = await log.TrackedAsync(ct).ConfigureAwait(false);
        return await rules.PlanCareerChangeAsync(active.Select(quest => quest.QuestId).ToHashSet(),
            tracked, before, after, ct).ConfigureAwait(false);
    }

    public async ValueTask ApplyAsync(SelectedSessionIdentity session, IReadOnlySet<int> incompatible, CancellationToken ct)
    {
        var log = logs.LogOf(session.AccountId, session.CharacterId);
        if (incompatible.Count != 0)
        {
            foreach (var quest in await log.CarriedAsync(ct).ConfigureAwait(false))
                if (incompatible.Contains(quest.QuestId)
                    && !await log.GiveUpAsync(quest.QuestId, ct).ConfigureAwait(false))
                    throw new InvalidOperationException("A career-bound accepted quest changed during settlement.");

            var tracked = await log.TrackedAsync(ct).ConfigureAwait(false);
            if (tracked.Any(incompatible.Contains))
                await log.TrackAsync([.. tracked.Where(id => !incompatible.Contains(id))], ct).ConfigureAwait(false);
        }
        await seeking.SynchronizeAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false);
    }
}
