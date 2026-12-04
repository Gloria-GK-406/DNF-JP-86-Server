using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class BattleshipGraciaDomainService(
    BattleshipGraciaRules rules, IEventManagementDomainService activities, IDailyResetRuleService daily,
    TimeProvider clock, IUsageQuotaDomainService quotas, IEventService events,
    IDungeonAdmissionDomainService admission, ICharacterDomainService characters,
    IDungeonStructureRuleService layouts, IDungeonVisitDomainService visits,
    IDungeonRunCombatDomainService combat, IItemDeliveryDomainService delivery,
    ISelectedSessionDomainService sessions, IDungeonEntryIntentDomainService intents,
    IOnlineCharacterRuntimeDomainService online) : IBattleshipGraciaDomainService
{
    public DungeonRunKind Kind => DungeonRunKind.BattleshipGracia;

    public async ValueTask<IReadOnlyList<(int DungeonId, int Remaining)>> RemainingAsync(
        CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        if (!await activities.IsOpenAsync<BattleshipGraciaEvent>(at, ct).ConfigureAwait(false))
            return [];
        var day = daily.PeriodDay(at);
        var remaining = new List<(int DungeonId, int Remaining)>();
        for (var id = BattleshipGraciaRules.Port; id <= BattleshipGraciaRules.Bridge; id++)
        {
            var used = await quotas.ReadAsync(character, UsageQuotaKey.BattleshipGraciaEntry(id, day), ct).ConfigureAwait(false);
            remaining.Add((id, Math.Max(0, rules.DailyEntries - (used?.UsedCount ?? 0))));
        }
        return remaining;
    }

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        var at = clock.GetUtcNow();
        if (!await activities.IsOpenAsync<BattleshipGraciaEvent>(at, ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);

        var intent = context.Facts.Intent;
        if (!BattleshipGraciaRules.Supports(context.DungeonId) || context.RequestMode != 0 || context.PracticeMode != 0
            || context.MirrorQuestId is not null || !BattleshipGraciaRules.IsEventGate(intent.SelectionOrigin)
            || intent.Kind is not (DungeonEntryIntentKind.Interactive or DungeonEntryIntentKind.Directed)
            || context.Participants.Count is < 1 or > 4)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (context.Facts.Difficulty != DungeonDifficulty.Normal)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DifficultyNotUnlocked);

        foreach (var member in context.Participants)
        {
            if (sessions.Find(member.AccountId) is not { } selected || selected.CharacterId != member.CharacterId
                || !sessions.IsInWorld(selected) || online.StandingOf(selected) is not null
                || intents.Find(selected)?.SelectionOrigin != intent.SelectionOrigin)
                return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);

            if (context.DungeonId > BattleshipGraciaRules.Port
                && await quotas.ReadAsync(member.CharacterId, UsageQuotaKey.BattleshipGraciaClear(context.DungeonId - 1), ct)
                    .ConfigureAwait(false) is not { UsedCount: 1 })
                return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
        }

        var day = daily.PeriodDay(at);
        return await admission.ExecuteAsync(context, new()
        {
            RequireMinimumLevel = true,
            ConsumesFatigue = false,
            EnforceOrdinaryDifficulty = false,
            Quota = new(UsageQuotaFamily.BattleshipGracia, day, rules.DailyEntries, context.DungeonId),
        }, async (receipt, token) =>
        {
            byte level = 0;
            foreach (var member in context.Participants)
            {
                var progress = await characters.Get(member.CharacterId).ProgressAsync(token).ConfigureAwait(false)
                    ?? throw new InvalidOperationException("Admitted battleship character lost its progression.");
                level = Math.Max(level, progress.Level);
            }
            return await visits.ResolveAndEnterAsync(layouts, context.Participants, context.DungeonId,
                context.Facts, receipt, layout => BattleshipGraciaRules.Prepare(layout, day, level), token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }

    public async ValueTask CompleteClearAsync(DungeonActorDeathClaim death,
        IReadOnlyList<SelectedSessionIdentity> participants, CancellationToken ct)
    {
        var run = combat.Find(death.CharacterId);
        if (run?.Layout.Mode is not DungeonRunMode.BattleshipGracia plan || run.RunId != death.RunId || !run.IsBossRoom
            || !combat.IsActorDeathClaimCurrent(death) || !combat.WillClearMap(death))
            throw new InvalidOperationException("Battleship settlement requires the current boss-room clear.");

        // The death use case validates the exact live recipients and holds the same transaction.
        var clearKey = UsageQuotaKey.BattleshipGraciaClear(run.Layout.DungeonId);
        var rewardKey = UsageQuotaKey.BattleshipGraciaReward(run.Layout.DungeonId, plan.EntryDay);
        var grants = rules.Rewards(run.Layout.DungeonId);
        foreach (var member in participants)
        {
            var clear = await quotas.ReadAsync(member.CharacterId, clearKey, ct).ConfigureAwait(false);
            var reward = await quotas.ReadAsync(member.CharacterId, rewardKey, ct).ConfigureAwait(false);
            List<UsageQuotaWrite> writes = [];
            if (clear is null) writes.Add(new(member.CharacterId, clearKey, null, new(1, null)));
            if (reward is null) writes.Add(new(member.CharacterId, rewardKey, null, new(1, null)));
            if (writes.Count == 0) continue;

            await events.DirectAsync(new BattleshipGraciaQuotaRecorded([.. writes]), ct).ConfigureAwait(false);
            if (reward is null && grants.Length > 0)
                await delivery.DeliverAsync(member.AccountId, member.CharacterId, grants,
                    "格拉西亚战舰通关奖励", ct, ItemDeliveryMode.MailOnly).ConfigureAwait(false);
        }
    }
}
