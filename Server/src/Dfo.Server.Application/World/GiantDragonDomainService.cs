using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class GiantDragonDomainService(IGiantDragonRuleService rules, IDungeonAdmissionDomainService admission,
    IDungeonStructureRuleService structures, IDungeonVisitDomainService visits, IDungeonRunQueryDomainService runs,
    ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService runtime,
    ICharacterQuestLogDomainService quests, ICharacterActivityAdmission activityAdmission) : IGiantDragonDomainService
{
    public bool Supports(int dungeonId) => rules.Supports(dungeonId);

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (!Supports(context.DungeonId) || context.RequestMode != 0 || context.PracticeMode != 0
            || context.MirrorQuestId is not null || context.Facts.Intent.Kind == DungeonEntryIntentKind.Cycle)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (!rules.IsOpen(context.DungeonId)) return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);
        GiantDragonEntryRule entry;
        try { entry = await rules.EntryAsync(context.DungeonId, ct).ConfigureAwait(false); }
        catch (InvalidDataException error) { return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message); }
        foreach (var member in context.Participants)
        {
            if (!sessions.TryGetInWorld(member.CharacterId, out var selected) || selected.AccountId != member.AccountId
                || runtime.PositionOf(selected) is not { } position || position.TownId != entry.TownId || position.AreaId != entry.AreaId)
                return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
            // Rechallenging a settled run is exempt; whether it is settled is the run's own state (spec-005 category b).
            if (activityAdmission.Conflict(ActivityAdmission.RunKindEntry, selected) is not null
                && !(context.Facts.Intent.Kind == DungeonEntryIntentKind.OrdinaryRechallenge
                    && runs.Find(member.CharacterId) is { IsSettled: true }))
                return new(null, DungeonEntryFailure.AlreadyInDungeon, member.Slot);
            if (entry.QuestId is { } quest)
            {
                var log = quests.LogOf(member.AccountId, member.CharacterId);
                var active = await log.FindCarriedAsync(quest, ct).ConfigureAwait(false) is not null;
                var cleared = (await log.ClearedAsync(ct).ConfigureAwait(false)).Any(x => x.QuestId == quest && x.Mark != 0);
                if (!entry.AcceptsQuest(active, cleared))
                    return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
            }
        }
        var facts = entry.IntentOverride is { } intent ? context.Facts with { Intent = intent } : context.Facts;
        return await admission.ExecuteAsync(context with { Facts = facts }, new() { RequireMinimumLevel = true }, async (receipt, token) =>
        {
            return await visits.ResolveAndEnterAsync(structures, context.Participants, context.DungeonId, facts, receipt,
                layout => layout with { Mode = new DungeonRunMode.GiantDragon(entry.TimeReward)
                { ClearCards = entry.TimeReward is null ? [] : entry.Dungeon.GiantDragonClearCards } }, token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }
}
