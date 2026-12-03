using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record YundyRunOptions(bool Enabled, int DailyEntries, YundyRunRules Rules);

internal sealed class YundyRunDomainService(YundyRunOptions options, IDungeonAdmissionDomainService admission,
    IDungeonStructureRuleService layouts, IDungeonVisitDomainService visits, IYundyRunAdmissionStore entries,
    DungeonRunStore.YundyRunService runs, IItemDeliveryDomainService delivery,
    IDailyResetRuleService days, TimeProvider clock, IEventManagementDomainService events,
    INpcShopDomainService shops) : IYundyRunDomainService
{
    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (!await events.IsOpenAsync<YundyRunEvent>(now, ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);
        if (context.DungeonId != YundyRun.DungeonId || context.Participants.Count != 1
            || context.RequestMode != 0 || context.PracticeMode != 0 || context.MirrorQuestId is not null
            || context.Facts.Difficulty != YundyRun.Difficulty || context.Facts.Intent.Kind is not DungeonEntryIntentKind.Directed)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);

        var day = days.PeriodDay(now);
        return await admission.ExecuteAsync(context, new() { RequireMinimumLevel = true, ConsumesFatigue = false }, async (receipt, token) =>
        {
            DungeonLayout layout;
            try
            {
                var topology = await layouts.ResolveTopologyAsync(YundyRun.DungeonId, context.Facts, Random.Shared.Next(), token)
                    .ConfigureAwait(false);
                if (topology is null)
                    return DungeonEntryAttempt.Refused(DungeonEntryFailure.DungeonNotFound);
                layout = await layouts.PrepareLayoutAsync(topology with { Mode = new DungeonRunMode.YundyRun(options.Rules) }, token)
                    .ConfigureAwait(false);
            }
            catch (InvalidDataException error)
            {
                return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message);
            }
            var attempt = await visits.EnterGrantedPartyAsync(context.Participants, layout, context.Facts, receipt, token)
                .ConfigureAwait(false);
            if (attempt.Entry?.Change is not { } change)
                return attempt;
            return await entries.TryConsumeAsync(context.Participants[0].AccountId, day, change.Run.RunId, options.DailyEntries, token)
                .ConfigureAwait(false) ? attempt : DungeonEntryAttempt.Refused(DungeonEntryFailure.DailyEntryLimitReached);
        }, ct).ConfigureAwait(false);
    }

    public async ValueTask<YundyRunResult?> ReportAsync(SelectedSessionIdentity session, YundyRunReport report, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (runs.StageReport(session, report, now) is not { } settlement)
            return null;
        if (settlement.Result.Awarded > 0)
        {
            var receipt = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId,
                [new(YundyRun.RewardItemId, settlement.Result.Awarded)], "勇士酷跑", ct, mailOverflow: true,
                new(MailDeliveryKey: $"yundy-run:{settlement.RunId.Value:N}")
                {
                    MailExpiresAt = now.AddDays(15),
                    NotifyOnline = true,
                })
                .ConfigureAwait(false);
            return settlement.Result with { Mailed = checked((int)receipt.MailedCount) };
        }
        return settlement.Result;
    }

    public ValueTask<NpcShopPurchaseResult> ExchangeAsync(SelectedSessionIdentity session, int offer,
        IEffectFootprintRecorder footprint, CancellationToken ct) =>
        offer is >= 1 and <= 5
            ? shops.PurchaseAsync(session, 490003400 + offer, 1, YundyRun.ShopId, YundyRun.ShopNpcId,
                clock.GetUtcNow(), footprint, ct)
            : ValueTask.FromResult(NpcShopPurchaseResult.Refused(NpcShopRejection.ShopUnavailable));
}
