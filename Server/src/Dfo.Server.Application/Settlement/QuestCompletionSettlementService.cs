using Dfo.Server.Abstractions.ExpertJobs;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Settlement;
using Dfo.Server.Application.Quests;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Settlement;

internal sealed class QuestCompletionSettlementService(IQuestCompletionDomainService completion,
    IQuestDefinitionDomainService definitions, IApplyEffectsDomainService apply, IEventService events,
    IGiantDragonCrystalExchangeDomainService crystalExchange,
    IMirrorAradQuestDomainService mirror, Dfo.Server.Abstractions.World.ISouthernDaleQuestDomainService southern,
    IExpertJobDomainService expertJobs, IQuestFactsDomainService questFacts,
    QuestOfferDomainService questOffers, GrowthSupportRescueQuest rescue) : IQuestCompletionSettlementDomainService
{
    public async ValueTask<QuestCompletionReceipt> FinishAsync(AccountId account, CharacterId character, ushort quest,
        ushort selection, ushort count, DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken ct, SelectedSessionIdentity? session = null)
    {
        footprint.DemandEffects(new(account, character, session));
        var context = new EffectExecutionContext(account, character, at, footprint, session);
        var definition = await definitions.FindAsync(quest, ct).ConfigureAwait(false);
        if (definition?.Grade == QuestGrade.Crack)
        {
            var prepared = await mirror.PrepareCompletionAsync(account, character, quest, selection, count, at, session, footprint, ct).ConfigureAwait(false);
            if (!prepared.Prepared) return new(false, quest, null, null, null, null, null) { MirrorCompletion = true };
            var applied = new ApplyEffectsResult([]);
            if (!prepared.AlreadyClaimed)
            {
                applied = await apply.ApplyAsync(context, prepared.Effects, ct).ConfigureAwait(false);
                footprint.DemandEffects(context.Owner);
                await events.DirectAsync(prepared.QuotaChange ?? throw new InvalidOperationException("Missing mirror quota decision."), ct).ConfigureAwait(false);
                footprint.DemandEffects(context.Owner);
                await mirror.CommitCompletionAsync(account, character, prepared, ct).ConfigureAwait(false);
            }
            return new(true, quest, prepared.Objective, prepared.Award, applied,
                await mirror.SnapshotAsync(account, character, ct).ConfigureAwait(false), null) { MirrorCompletion = true };
        }
        if (count != 1 && quest is Dfo.Server.Abstractions.World.ISouthernDaleQuestDomainService.QuestId
                or GrowthSupportRescueQuest.QuestId)
            return new(false, quest, null, null, null, null, null);
        var ordinary = await completion.PrepareAsync(account, character, quest, selection, count, at, footprint, ct, session).ConfigureAwait(false);
        if (!ordinary.Prepared) return new(false, quest, null, null, null, ordinary.Projection, null);
        var plan = ordinary.Plan ?? throw new InvalidOperationException("Missing prepared quest plan.");
        footprint.DemandEffects(context.Owner);
        if (definition is not null && QuestAvailabilityRuleService.IsManagedDaily(definition))
        {
            // Seed the current cycle while this quest is still carried, even when delivery
            // is the first action after reset.
            var subject = await questFacts.SubjectAsync(account, character, ct).ConfigureAwait(false);
            _ = await questOffers.ReadAvailableAsync(subject, ct).ConfigureAwait(false);
            // Prepared completion already verifies the carried task. Older saves can carry
            // multiple members of one group, and each of them may still be delivered.
            questOffers.RemoveOnCommit(character, definition);
        }
        if (quest == Dfo.Server.Abstractions.World.ISouthernDaleQuestDomainService.QuestId
            && (!await southern.TryCompleteAsync(character, ct).ConfigureAwait(false)))
            return new(false, quest, null, null, null, ordinary.Projection, null);
        if (quest == IGiantDragonCrystalExchangeDomainService.QuestId
            && !await crystalExchange.TryCompleteAsync(character, ct).ConfigureAwait(false))
            return new(false, quest, null, null, null, ordinary.Projection, null);
        if (quest == GrowthSupportRescueQuest.QuestId
            && !await rescue.TryHandInAsync(character, at, ct).ConfigureAwait(false))
            return new(false, quest, null, null, null, ordinary.Projection, null);
        var result = await apply.ApplyAsync(context, plan.Effects, ct).ConfigureAwait(false);
        footprint.DemandEffects(context.Owner);
        var profession = ordinary.ExpertJobGrant;
        if (profession is not null
            && !await expertJobs.Get(character).JoinFromQuestAsync(profession, ct).ConfigureAwait(false))
            throw new InvalidOperationException("The expert-job quest could not grant its reward.");
        await events.EnqueueAsync(new QuestCompleted(character, quest), ct).ConfigureAwait(false);
        var projection = plan.Projection is null ? null : await mirror.MergeAsync(character, plan.Projection, ct).ConfigureAwait(false);
        return new(true, quest, ordinary.Objective, plan.Award, result, projection, plan.GrowType)
        {
            Awakening = plan.Awakening,
            ExpertJob = profession?.Type,
            DailyChallenge = definition?.Grade == QuestGrade.Challenge,
        };
    }
}
