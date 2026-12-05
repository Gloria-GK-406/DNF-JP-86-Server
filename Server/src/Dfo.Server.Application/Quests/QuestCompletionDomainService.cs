using System.Collections.Immutable;
using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Abstractions.ExpertJobs;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Benefits;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Quests;

internal sealed class QuestCompletionDomainService(ICharacterDomainService characters,
    ICharacterContainerDomainService containers, IConsumableStateDomainService state,
    ICharacterSkillStateDomainService skills, IQuestCompletionEffectRuleService rules,
    IInventoryEffectPreflightDomainService preview,
    ICharacterCarriedGoldTable gold,
    IMirrorAradQuestDomainService mirror,
    Dfo.Server.Abstractions.Marriage.IMarriageQuestDomainService marriage,
    IQuestFactsDomainService questFacts, IQuestAvailabilityRuleService availability,
    IExpertJobQueryDomainService expertJobs, GameplayBenefitsQuery<QuestExperienceBenefitContext> experienceBenefits,
    IDailyChallengeDomainService dailyChallenges, RoundTableQuestPolicy roundTable)
    : IQuestCompletionDomainService
{
    public async ValueTask<QuestCompletionPreparation> PrepareAsync(AccountId account, CharacterId id, ushort quest,
        ushort selection, ushort count, DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken ct, SelectedSessionIdentity? session = null)
    {
        footprint.DemandEffects(new(account, id, session));
        QuestCompletionPreparation Refuse(QuestProgressSnapshot? projection = null) => new(false, quest, null, null, projection);
        var definition = await rules.DefinitionAsync(quest, ct).ConfigureAwait(false);
        if (definition is null || definition.IsManagedByAchievement) return Refuse();
        if (RoundTableQuestPolicy.Owns(definition)
            && (!roundTable.AtQuestNpc(id, quest) || !await roundTable.IsOpenAsync(ct).ConfigureAwait(false)))
            return Refuse();
        if (QuestAvailabilityRuleService.MayBeExpertJobQuest(definition)
            && await availability.IsExpertJobQuestAsync(definition, ct).ConfigureAwait(false)
            && !await availability.MeetsRequirementsAsync(definition,
                await questFacts.SubjectAsync(account, id, ct).ConfigureAwait(false), ct).ConfigureAwait(false))
            return Refuse();
        var character = characters.Get(id);
        if (definition.Grade == QuestGrade.Wedding
            && !await marriage.CanCompleteAsync(account, id, quest, ct).ConfigureAwait(false)) return Refuse();
        var identity = await character.IdentityAsync(ct).ConfigureAwait(false);
        var progress = await character.ProgressAsync(ct).ConfigureAwait(false);
        var bag = containers.FindContainer(id, InventoryContainerType.Main);
        var heldGold = await gold.FindAsync(id, ct).ConfigureAwait(false);
        if (identity is null || progress is null || bag is null || heldGold is null) return Refuse();
        var quests = await state.QuestsAsync(account, id, ct).ConfigureAwait(false);
        var dailyChallenge = definition.Grade == QuestGrade.Challenge;
        if (dailyChallenge && (session is null || quests.Cleared.Any(x => x.QuestId == quest && x.Mark != 0)
            || !await dailyChallenges.CanClaimEntryAsync(id, quest, definition.ObjectiveTypeCode == "seeking", at, ct).ConfigureAwait(false)))
            return Refuse();
        var main = await bag.GetAllAsync(ct).ConfigureAwait(false);
        var shared = containers.FindContainer(id, InventoryContainerType.SharedMaterial) is { } sharedContainer
            ? await sharedContainer.GetAllAsync(ct).ConfigureAwait(false) : [];
        var facts = new QuestCompletionFacts(identity, progress, quests, main, heldGold, null, null)
        {
            SharedMaterials = shared,
            DailyChallenge = dailyChallenge,
        };
        var effective = await rules.EffectiveAsync(quests, main.Select(item => item.Snapshot), heldGold.Carried, ct,
            shared.Select(item => item.Snapshot)).ConfigureAwait(false);
        var projected = effective.Any(x => quests.Carried.Single(y => y.Slot == x.Slot).TriggerValue != x.TriggerValue)
            ? new QuestProgressSnapshot(effective) : null;
        if (projected is not null)
            projected = await mirror.MergeAsync(id, projected, ct).ConfigureAwait(false);
        if (!dailyChallenge && effective.FirstOrDefault(x => x.QuestId == quest) is not { TriggerValue: 0 }) return Refuse(projected);
        var reward = rules.Rewards(definition, facts, selection, count);
        if (!reward.IsValid) return Refuse(projected);
        if (reward.Plan!.GrowType is not null || reward.Plan.Awakening is not null)
            facts = facts with { Skills = await skills.ReadAsync(id, ct).ConfigureAwait(false), Builds = await skills.BuildsAsync(id, ct).ConfigureAwait(false) };
        if (reward.Plan.GrowType is not null)
        {
            var expertJob = await expertJobs.ReadAsync(id, ct).ConfigureAwait(false);
            if (await expertJobs.DescribeAsync(expertJob, ct).ConfigureAwait(false) is { } expertProgress)
                facts = facts with { ExpertSkillGrants = expertProgress.GrantedSkills };
        }
        var rewards = await rules.RewardsAsync(reward.Plan, facts, ct).ConfigureAwait(false);
        var context = new EffectExecutionContext(account, id, at, footprint, session);
        var inventory = await preview.PreviewWithHoldingsAsync(context, rewards, ct).ConfigureAwait(false);
        var goldEntry = rewards.OfType<SetQuestRewardGoldEffect>().Any(x => x.Value > x.Expected) ? 1 : 0;
        if (inventory.Rejection != InventoryEffectRejection.None
            || inventory.RewardEntries + goldEntry > byte.MaxValue)
            return Refuse(projected);
        if (reward.Plan.Experience > 0)
        {
            var declared = await experienceBenefits.ReadAtAsync(new(identity, definition), at, ct,
                GameplayBenefitScope.Global, GameplayBenefitScope.For(id)).ConfigureAwait(false);
            facts = facts with
            {
                ExperienceModifiers = ExperienceRuleService.ModifiersFor(ExperienceEvent.QuestCompletion,
                    declared.Effects<ExperienceBenefit>().ToImmutableArray()),
            };
        }
        var plan = await rules.CompleteAsync(quest, reward.Plan, facts, rewards, inventory.Holdings!, ct).ConfigureAwait(false);
        var profession = reward.Plan.ExpertJob is { } type
            ? new ExpertJobQuestGrant(new(account, id), quest, type) : null;
        return new(true, quest, definition.ObjectiveTypeCode, plan with { Reward = reward.Plan }, plan.Projection)
        {
            ExpertJobGrant = profession,
        };
    }
}
