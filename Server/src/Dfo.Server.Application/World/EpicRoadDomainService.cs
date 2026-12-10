using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record EpicRoadLootOptions(bool DropsEquipment);

internal sealed class EpicRoadDomainService(IEpicRoadAccessDomainService access, TimeProvider clock, EpicRoadLootOptions loot,
    ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService runtime,
    ICharacterDomainService characters, ICharacterFatigueDomainService fatigue,
    IDungeonRunQueryDomainService runs, IDungeonAdmissionDomainService admission,
    IDungeonStructureRuleService layouts, IDungeonVisitDomainService visits) : IEpicRoadDomainService
{
    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        var at = clock.GetUtcNow();
        if (!await access.IsOpenAsync(at, ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DungeonNotFound);
        if (context.IsRaidChannel || context.Participants.Count != 1 || context.RequestMode != 0
            || context.PracticeMode != 0 || context.MirrorQuestId is not null
            || context.Facts.Intent.Kind is not (DungeonEntryIntentKind.Interactive or DungeonEntryIntentKind.Directed))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (context.Facts.Difficulty != DungeonDifficulty.Normal)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DifficultyNotUnlocked);

        var member = context.Participants[0];
        if (!sessions.TryGetInWorld(member.CharacterId, out var session) || session.AccountId != member.AccountId
            || runtime.PositionOf(session) is not { TownId: IEpicRoadDomainService.TownId, AreaId: IEpicRoadDomainService.GateArea })
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (runs.Find(member.CharacterId) is not null)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.AlreadyInDungeon);
        if ((await fatigue.BalanceAtAsync(member.CharacterId, at, ct).ConfigureAwait(false)).Remaining < 3)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.InsufficientFatigue);
        var character = await characters.Get(member.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
        if (character is not { Level: >= 17 }) return DungeonEntryAttempt.Refused(DungeonEntryFailure.LevelTooLow);

        if (await access.RemainingAsync(member.AccountId, at, ct).ConfigureAwait(false) == 0)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DailyEntryLimitReached);
        return await admission.ExecuteAsync(context, new() { RequireMinimumLevel = true }, async (receipt, token) =>
        {
            if (!await access.TrySpendEntryAsync(member.AccountId, at, token).ConfigureAwait(false))
                return DungeonEntryAttempt.Refused(DungeonEntryFailure.DailyEntryLimitReached);
            return await visits.ResolveAndEnterAsync(layouts, context.Participants, context.DungeonId, context.Facts, receipt,
                layout => layout with { Mode = new DungeonRunMode.EpicRoad(loot.DropsEquipment),
                    FixedMonsterLevel = character.Level, EntryOnlyFatigue = 3 }, token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }
}
