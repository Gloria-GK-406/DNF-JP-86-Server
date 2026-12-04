using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class MoroLaboratoryEntryDomainService(IDungeonAdmissionDomainService admission,
    MoroLaboratoryRuleService rules, IDungeonVisitDomainService visits, IEventManagementDomainService events,
    ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService locations,
    ICharacterActivityAdmission activity, ICharacterDomainService characters, IUsageQuotaDomainService quotas,
    TimeProvider clock) : IMoroLaboratoryEntryDomainService
{
    public async ValueTask<byte> ReadRemainingEntriesAtAsync(CharacterId characterId, DateTimeOffset at, CancellationToken ct)
    {
        var quota = rules.AdmissionQuota(at);
        var usage = await quotas.ReadAsync(characterId, quota.Key, ct).ConfigureAwait(false);
        return MoroLaboratoryRuleService.RemainingEntries(quota, usage?.UsedCount ?? 0);
    }

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (context.DungeonId != MoroLaboratory.DungeonId || context.RequestMode != 0 || context.PracticeMode != 0
            || context.MirrorQuestId is not null || context.Facts.Intent.Kind != DungeonEntryIntentKind.Interactive
            || context.Participants.Count is < 1 or > 4)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);

        var now = clock.GetUtcNow();
        if (!await events.IsOpenAsync<MoroLaboratoryEvent>(now, ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);

        byte enemyLevel = 1;
        foreach (var member in context.Participants)
        {
            var session = sessions.Find(member.AccountId);
            if (session?.CharacterId != member.CharacterId || !sessions.IsInWorld(session)
                || locations.PositionOf(session) is not { } position
                || !await rules.IsGateAsync(position, ct).ConfigureAwait(false))
                return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
            if (activity.Conflict(ActivityAdmission.RunKindEntry, session) is not null)
                return new(null, DungeonEntryFailure.AlreadyInDungeon, member.Slot);
            var progress = await characters.Get(member.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
            if (progress is null)
                return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
            enemyLevel = Math.Max(enemyLevel, progress.Level);
        }

        var facts = context.Facts with { Difficulty = DungeonDifficulty.Normal };
        DungeonLayout? layout;
        try { layout = await rules.PrepareAsync(facts, enemyLevel, ct).ConfigureAwait(false); }
        catch (InvalidDataException error) { return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message); }
        if (layout is null)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid);

        return await admission.ExecuteAsync(context with { Facts = facts }, new()
        {
            RequireMinimumLevel = true,
            EnforceOrdinaryDifficulty = false,
            ConsumesFatigue = false,
            RequiredItemsOverride = [],
            Quota = rules.AdmissionQuota(now),
        }, (receipt, token) => visits.EnterGrantedPartyAsync(context.Participants, layout, facts, receipt, token), ct)
            .ConfigureAwait(false);
    }
}
