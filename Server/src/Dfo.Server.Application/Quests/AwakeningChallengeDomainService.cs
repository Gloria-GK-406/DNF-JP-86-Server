using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Application.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Quests;

internal sealed class AwakeningChallengeDomainService(
    DungeonRunStore.SkillPaymentService payments, ICharacterSkillStateDomainService skills,
    DailyChallengeRuleService rules, IEventService events) : IAwakeningChallengeDomainService
{
    public void RecordPaidCubes(SelectedSessionIdentity session, long ordinal, MaterialDebit debit)
    {
        if (debit.Cost is { ItemId: 3037, Count: > 0 } cost)
            payments.Record(session, ordinal, cost.Count);
    }

    public bool HasPayment(SelectedSessionIdentity session, long castOrdinal) => payments.HasPayment(session, castOrdinal);

    public async ValueTask<bool> RecordCastAsync(SelectedSessionIdentity session, long castOrdinal, int skillId, CancellationToken ct)
    {
        if (payments.Take(session, castOrdinal) is not { } cubes
            || await skills.ReadAsync(session.CharacterId, ct).ConfigureAwait(false) is not { Career.Awakening: > 0 } facts)
            return false;

        if (!rules.MatchesFirstAwakeningCost(facts.Career, skillId, cubes))
            return false;

        var builds = await skills.BuildsAsync(session.CharacterId, ct).ConfigureAwait(false);
        if (!facts.Pages.Any(page => page.PageIndex == builds.Active.Value
            && page.Skills.Any(learned => learned.SkillId == skillId && learned.Level > 0)))
            return false;

        await events.EnqueueAsync(new FirstAwakeningUsed(session.CharacterId), ct).ConfigureAwait(false);
        return true;
    }
}
