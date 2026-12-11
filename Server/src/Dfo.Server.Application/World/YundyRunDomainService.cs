using System.Collections.Immutable;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class YundyRunDomainService(YundyRunRuleService rules, IDungeonAdmissionDomainService admission,
    IDungeonStructureRuleService layouts, IDungeonVisitDomainService visits, IDailyDungeonEntryLedger entries,
    DungeonRunStore.YundyRunService runs, IItemDeliveryDomainService delivery,
    IDailyResetRuleService days, TimeProvider clock, IContentGate gate,
    INpcShopDomainService shops) : IYundyRunDomainService
{
    public async ValueTask<byte?> ReadRemainingEntriesAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        if (!rules.Enabled) return null;
        if (!await gate.IsAvailableAsync(GatedContent.Dungeon(YundyRun.DungeonId), now, ct).ConfigureAwait(false)) return 0;
        var consumed = await entries.ReadConsumedAsync(YundyRun.DungeonId, account, days.PeriodDay(now), ct).ConfigureAwait(false);
        return rules.RemainingEntries(consumed);
    }

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (!await gate.IsAvailableAsync(GatedContent.Dungeon(YundyRun.DungeonId), now, ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);
        if (await rules.PlanEntryAsync(context, ct).ConfigureAwait(false) is not { } plan)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);

        var day = days.PeriodDay(now);
        context = context with { Facts = plan.Facts };
        return await admission.ExecuteAsync(context, plan.Admission, async (receipt, token) =>
        {
            DungeonLayout layout;
            try
            {
                var topology = await layouts.ResolveTopologyAsync(context.DungeonId, plan.Facts, Random.Shared.Next(), token)
                    .ConfigureAwait(false);
                if (topology is null)
                    return DungeonEntryAttempt.Refused(DungeonEntryFailure.DungeonNotFound);
                layout = await layouts.PrepareLayoutAsync(topology with { Mode = plan.Mode }, token)
                    .ConfigureAwait(false);
            }
            catch (InvalidDataException error)
            {
                return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message);
            }
            var attempt = await visits.EnterGrantedPartyAsync(context.Participants, layout, plan.Facts, receipt, token)
                .ConfigureAwait(false);
            if (attempt.Entry?.Change is not { } change)
                return attempt;
            return await entries.TryConsumeAsync(YundyRun.DungeonId, context.Participants[0].AccountId, day, change.Run.RunId, plan.DailyLimit, token)
                .ConfigureAwait(false) ? attempt : DungeonEntryAttempt.Refused(DungeonEntryFailure.DailyEntryLimitReached);
        }, ct).ConfigureAwait(false);
    }

    public async ValueTask ReportAsync(SelectedSessionIdentity session, YundyRunReport report, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (runs.PrepareReport(session, report, now) is not { } settlement)
            return;
        ImmutableArray<BusinessSlot> rewardSlots = [];
        if (settlement.Reward is { } reward)
        {
            // Commit the reward before exit; the town-return command refreshes the changed slots.
            var receipt = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId,
                [new(reward.ItemId, reward.Count)], "勇士酷跑", ct, mailOverflow: true,
                new(MailDeliveryKey: $"yundy-run:{settlement.RunId.Value:N}")
                {
                    MailExpiresAt = reward.MailExpiresAt,
                })
                .ConfigureAwait(false);
            rewardSlots = receipt.Inventory.Select(addition => addition.Slot).Distinct().ToImmutableArray();
        }
        runs.StageSettlement(settlement.RunId, settlement.Expected, rewardSlots);
    }

    public ValueTask<NpcShopPurchaseResult> ExchangeAsync(SelectedSessionIdentity session, int offer,
        IEffectFootprintRecorder footprint, CancellationToken ct) =>
        rules.ExchangeOffer(offer) is { } shopOffer
            ? shops.PurchaseAsync(session, shopOffer.ItemId, 1, shopOffer.ShopId, shopOffer.NpcId,
                clock.GetUtcNow(), footprint, ct)
            : ValueTask.FromResult(NpcShopPurchaseResult.Refused(NpcShopRejection.ShopUnavailable));
}
