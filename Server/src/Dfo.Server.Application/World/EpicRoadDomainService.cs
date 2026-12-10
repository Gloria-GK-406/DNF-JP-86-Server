using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class EpicRoadDomainService(IEpicRoadAccessDomainService access, TimeProvider clock, EpicRoadRuleService rules,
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
        if (EpicRoadRuleService.AdmissionRefusal(context) is { } refusal)
            return DungeonEntryAttempt.Refused(refusal);

        var member = context.Participants[0];
        if (!sessions.TryGetInWorld(member.CharacterId, out var session) || session.AccountId != member.AccountId
            || !EpicRoadRuleService.IsEntrance(runtime.PositionOf(session)))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (runs.Find(member.CharacterId) is not null)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.AlreadyInDungeon);
        var balance = await fatigue.BalanceAtAsync(member.CharacterId, at, ct).ConfigureAwait(false);
        if (!EpicRoadRuleService.HasEntryFatigue(balance.Remaining))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.InsufficientFatigue);
        var character = await characters.Get(member.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
        if (character is not { Level: var level } || !EpicRoadRuleService.MeetsMinimumLevel(level))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.LevelTooLow);

        if (await access.RemainingAsync(member.AccountId, at, ct).ConfigureAwait(false) == 0)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DailyEntryLimitReached);
        return await admission.ExecuteAsync(context, rules.AdmissionOptions, async (receipt, token) =>
        {
            if (!await access.TrySpendEntryAsync(member.AccountId, at, token).ConfigureAwait(false))
                return DungeonEntryAttempt.Refused(DungeonEntryFailure.DailyEntryLimitReached);
            return await visits.ResolveAndEnterAsync(layouts, context.Participants, context.DungeonId, context.Facts, receipt,
                layout => rules.PrepareLayout(layout, level), token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }
}
