using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Quests;

internal sealed class AwakeningChallengeDomainService(
    DungeonRunStore.SkillPaymentService payments, ICharacterSkillStateDomainService skills,
    ISkillRuleDefinitionSource definitions, IEventService events) : IAwakeningChallengeDomainService
{
    public bool CanOffer(CharacterCareer career) => FirstAwakenings(career).Any();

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

        if (!FirstAwakenings(facts.Career).Any(skill => skill.SkillId == skillId && skill.FixedColorlessCubeCost == cubes))
            return false;

        var builds = await skills.BuildsAsync(session.CharacterId, ct).ConfigureAwait(false);
        if (!facts.Pages.Any(page => page.PageIndex == builds.Active.Value
            && page.Skills.Any(learned => learned.SkillId == skillId && learned.Level > 0)))
            return false;

        await events.EnqueueAsync(new FirstAwakeningUsed(session.CharacterId), ct).ConfigureAwait(false);
        return true;
    }

    private IEnumerable<SkillRuleDefinition> FirstAwakenings(CharacterCareer career)
    {
        var catalog = definitions.Get(career.Job);
        foreach (var grant in catalog.FreeGrants)
            if (grant.IsAwakeningSkill && grant.Awakening == 1 && grant.GrowType == career.GrowType
                && catalog.Skills.GetValueOrDefault(grant.SkillId) is { IsActive: true, FixedColorlessCubeCost: > 0 } skill)
                yield return skill;
    }
}
