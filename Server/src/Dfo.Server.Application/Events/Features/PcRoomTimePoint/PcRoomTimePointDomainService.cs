using System.Text.Json;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Dfo.Server.Application.Sessions;

namespace Dfo.Server.Application.Events;

internal sealed class PcRoomTimePointDomainService(IEventPersistence events, IEventPeriodRuleService periods,
    IPcRoomTimePointEligibility eligibility, IPcRoomTimePointPersistence store, IDailyResetRuleService reset,
    PcRoomTimePointEvent declaration, IItemDeliveryDomainService delivery, SelectedSessionDomainService sessions)
    : IPcRoomTimePointDomainService, IEventInfoEntryDomainService
{
    public async ValueTask<EventInfo[]> GetEventInfoEntriesAsync(AccountId account, DateTimeOffset now, CancellationToken ct) =>
        await ActiveAsync(account, now, ct) is { } active
            ? [PcRoomTimePointEvent.Definition.DetailedInfo(active.Configuration, "")]
            : [];

    public async ValueTask<PcRoomTimePointState?> StateAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        if (await ActiveAsync(account, now, ct) is not { } active) return null;
        return Project(active.Rules, await ReadAsync(active, account, Day(now), ct));
    }

    public async ValueTask<PcRoomTimePointResult> ProcessAsync(SelectedSessionIdentity session, DateTimeOffset now,
        PcRoomTimePointRequest request, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session) || sessions.WorldInterval(session) is not { } interval
            || !eligibility.IsEligible(session.AccountId)) return default;
        await events.AcquireWriteAsync(ct);
        if (await ActiveAsync(session.AccountId, now, ct) is not { } active) return default;

        var account = session.AccountId;
        await AccrueAsync(active, account, interval.Start, now, ct);
        var day = Day(now);
        var progress = await ReadAsync(active, account, day, ct);
        var reward = Claimable(request, active.Rules, progress);
        if (reward is null || !await store.MarkClaimedAsync(active.Configuration.SeasonId, account, day,
                1 << request.Index, request.Action == PcRoomTimePointAction.Period, ct))
            return new(Project(active.Rules, progress));

        var mailScope = request.Action == PcRoomTimePointAction.Period ? -1 : day;
        var deliveryKey = FormattableString.Invariant(
            $"pcroom-time-point:{active.Configuration.SeasonId}:{account.Value}:{mailScope}:{request.Index}");
        await delivery.DeliverAsync(account, session.CharacterId, [new ItemDeliveryGrant(reward.ItemId, reward.Count)],
            active.Configuration.Title, ct, ItemDeliveryMode.MailOnly, new(null, deliveryKey));
        return new(Project(active.Rules, await ReadAsync(active, account, day, ct)), Claimed: true);
    }

    public (DateTimeOffset Start, DateTimeOffset End)? DepartureInterval(SelectedSessionIdentity session, DateTimeOffset now) =>
        eligibility.IsEligible(session.AccountId) && sessions.WorldInterval(session) is { } interval
            ? (interval.Start, interval.End ?? now) : null;

    public async ValueTask DepartAsync(AccountId account, DateTimeOffset entered, DateTimeOffset ended, CancellationToken ct)
    {
        if (!eligibility.IsEligible(account) || ended <= entered) return;
        await events.AcquireWriteAsync(ct);
        var configuration = await events.ConfigurationAsync(PcRoomTimePointEvent.Definition.EventId, ct);
        if (configuration?.EndsAt is { } end && ended >= end)
            ended = end.AddTicks(-1);
        if (await ActiveAsync(account, ended, ct) is { } active)
            await AccrueAsync(active, account, entered, ended, ct);
    }

    private async ValueTask<ActivePeriod?> ActiveAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        if (!eligibility.IsEligible(account)) return null;
        var configuration = await events.ConfigurationAsync(PcRoomTimePointEvent.Definition.EventId, ct);
        if (configuration?.State is not { } frozen || !periods.IsActive(configuration, now)
            || (await declaration.CheckAvailabilityAsync(configuration, prepareState: false, ct)).UnavailableReason is not null)
            return null;
        return new(configuration, frozen.Deserialize<PcRoomTimePointDefinition>()!);
    }

    private async ValueTask AccrueAsync(ActivePeriod active, AccountId account, DateTimeOffset entered, DateTimeOffset ended,
        CancellationToken ct)
    {
        var from = entered.ToUnixTimeMilliseconds();
        var configuration = active.Configuration;
        from = Math.Max(from, configuration.StartsAt!.Value.ToUnixTimeMilliseconds());
        // An enable or configuration edit is a new accrual boundary for already connected sessions.
        if (configuration.UpdatedAt is { } updated) from = Math.Max(from, updated.ToUnixTimeMilliseconds());
        var until = ended.ToUnixTimeMilliseconds();
        if (from >= until) return;

        var checkpoint = await ReadAsync(active, account, Day(ended), ct);
        from = Math.Max(from, checkpoint.CreditedThrough);
        while (from < until)
        {
            var day = Day(DateTimeOffset.FromUnixTimeMilliseconds(from));
            var endOfDay = DateTimeOffset.FromUnixTimeMilliseconds(day).AddDays(1).ToUnixTimeMilliseconds();
            var segmentEnd = Math.Min(until, endOfDay);
            await store.AccrueAsync(configuration.SeasonId, account, day, from, segmentEnd, active.Rules.Daily[^1].Required, ct);
            from = segmentEnd;
        }
    }

    private long Day(DateTimeOffset now) => reset.PeriodStart(now).ToUnixTimeMilliseconds();

    private ValueTask<PcRoomTimePointProgress> ReadAsync(ActivePeriod active, AccountId account, long day, CancellationToken ct) =>
        store.ProgressAsync(active.Configuration.SeasonId, account, day, active.Rules.Daily[^1].Required, ct);

    private static PcRoomTimePointReward? Claimable(PcRoomTimePointRequest request, PcRoomTimePointDefinition rules,
        PcRoomTimePointProgress progress)
    {
        var (stages, value, claimed) = request.Action switch
        {
            PcRoomTimePointAction.Daily => (rules.Daily, progress.DailyMilliseconds, progress.DailyClaimed),
            PcRoomTimePointAction.Period => (rules.Period, (long)progress.CompletedDays, progress.PeriodClaimed),
            _ => (Array.Empty<PcRoomTimePointReward>(), 0L, (byte)0),
        };

        if ((uint)request.Index >= (uint)stages.Length || value < stages[request.Index].Required
            || (claimed & (1 << request.Index)) != 0) return null;
        return stages[request.Index];
    }

    private static PcRoomTimePointState Project(PcRoomTimePointDefinition rules, PcRoomTimePointProgress progress)
    {
        uint gray = 0;
        for (var index = 0; index < rules.Period.Length; index++)
            if (progress.CompletedDays >= rules.Period[index].Required && (progress.PeriodClaimed & (1 << index)) != 0)
                gray |= 1u << index;

        return new((uint)(progress.DailyMilliseconds / 1000), progress.CompletedDays, progress.DailyClaimed, gray);
    }

    private sealed record ActivePeriod(EventConfiguration Configuration, PcRoomTimePointDefinition Rules);
}
