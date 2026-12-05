using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class BeanstalkDungeonDomainService(BeanstalkDomainService beanstalk, BeanstalkRuleService rules,
    IBeanstalkPersistence state, ISelectedSessionDomainService sessions, ICharacterDomainService characters,
    IDungeonAdmissionDomainService admission, IDungeonStructureRuleService layouts,
    IDungeonVisitDomainService visits, IItemDeliveryDomainService delivery, TimeProvider clock)
    : IBeanstalkDungeonDomainService, IDungeonBossClearHook
{
    public DungeonRunKind Kind => DungeonRunKind.Beanstalk;
    public bool Supports(int dungeonId) => rules.Supports(dungeonId);

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (!Supports(context.DungeonId) || context.Participants.Count != 1 || context.RequestMode != 0
            || context.PracticeMode != 0 || context.MirrorQuestId is not null
            || context.Facts.Intent != DungeonEntryIntent.Directed(context.DungeonId))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (!BeanstalkRuleService.AllowsDifficulty(context.Facts.Difficulty))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DifficultyNotUnlocked);
        var member = context.Participants[0];
        if (!sessions.TryGetInWorld(member.CharacterId, out var session) || session.AccountId != member.AccountId
            || !await beanstalk.InSeriaRoomAsync(session, standing: false, ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (await beanstalk.ActiveAsync(clock.GetUtcNow(), ct).ConfigureAwait(false) is not { } active)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);
        if (await state.ReadStageAsync(active.SeasonId, member.CharacterId, ct).ConfigureAwait(false) != BeanstalkRuleService.MatureStage)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (await characters.Get(member.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } progress)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.LevelTooLow);
        DungeonLayout planned;
        try
        {
            var topology = await layouts.ResolveTopologyAsync(context.DungeonId, context.Facts, Random.Shared.Next(), ct)
                .ConfigureAwait(false);
            if (topology is null || rules.Plan(topology, progress.Level) is not { } activityLayout)
                return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, "Missing beanstalk boss maps.");
            planned = await layouts.PrepareLayoutAsync(activityLayout, ct).ConfigureAwait(false);
        }
        catch (InvalidDataException error)
        {
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message);
        }

        return await admission.ExecuteAsync(context, new()
            {
                RequireMinimumLevel = true, ConsumesFatigue = false, EnforceOrdinaryDifficulty = false,
            },
            async (receipt, token) =>
            {
                var attempt = await visits.EnterGrantedPartyAsync(context.Participants, planned, context.Facts, receipt, token)
                    .ConfigureAwait(false);
                if (attempt.Entry is not null)
                    await state.SaveStageAsync(active.SeasonId, member.CharacterId, 0, token).ConfigureAwait(false);
                return attempt;
            }, ct).ConfigureAwait(false);
    }

    public async ValueTask CompleteClearAsync(DungeonActorDeathClaim death,
        IReadOnlyList<SelectedSessionIdentity> participants, CancellationToken ct)
    {
        var count = rules.EggReward(death.ActorState?.Actor.Code ?? 0);
        if (count == 0) return;
        var player = participants.Single();
        await delivery.DeliverAsync(player.AccountId, player.CharacterId, [new(BeanstalkRuleService.EggId, count)],
            "魔豆藤挑战奖励", ct, ItemDeliveryMode.MailOnly,
            new(null, $"beanstalk-eggs:{death.RunId.Value:N}:{player.CharacterId.Value}")).ConfigureAwait(false);
    }
}
