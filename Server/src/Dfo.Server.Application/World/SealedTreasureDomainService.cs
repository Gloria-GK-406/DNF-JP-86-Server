using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class SealedTreasureDomainService(ISealedTreasureRuleService rules,
    IDungeonAdmissionDomainService admission, IDungeonStructureRuleService layouts,
    IDungeonVisitDomainService visits,
    IEventManagementDomainService activities, TimeProvider clock,
    CharacterActivityReading activityReading, OrdinaryRunActivityReader runActivity) : ISealedTreasureDomainService
{
    public bool Supports(int dungeonId) => rules.Supports(dungeonId);

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (!Supports(context.DungeonId) || context.RequestMode != 0 || context.PracticeMode != 0
            || context.MirrorQuestId is not null || context.Facts.Intent.Kind == DungeonEntryIntentKind.Cycle)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (!await activities.IsOpenAsync(rules.EventId, clock.GetUtcNow(), ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);
        Dfo.Server.Abstractions.Content.DungeonDefinition definition;
        try { definition = await rules.DefinitionAsync(ct).ConfigureAwait(false); }
        catch (InvalidDataException error) { return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message); }
        if (context.Participants.Count != definition.PartyLimit)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        // A member is named by character alone and may have no current selection, so the row is asked by character
        // (spec-005 category d).
        if (context.Participants.Any(x => activityReading.ConflictOfCharacter(ActivityAdmission.RunKindEntry, x.CharacterId, runActivity) is not null))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.AlreadyInDungeon);
        return await admission.ExecuteAsync(context, new() { RequireMinimumLevel = true }, async (receipt, token) =>
        {
            return await visits.ResolveAndEnterAsync(layouts, context.Participants, context.DungeonId, context.Facts, receipt,
                layout => layout with { Mode = new DungeonRunMode.Plain(DungeonRunKind.SealedTreasure) }, token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }
}
