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
    PcRoomTimePointRuleService rules, IItemDeliveryDomainService delivery, SelectedSessionDomainService sessions)
    : IPcRoomTimePointDomainService, IEventInfoEntryDomainService
{
    public async ValueTask<EventInfo[]> GetEventInfoEntriesAsync(AccountId account, DateTimeOffset now, CancellationToken ct) =>
        await ActiveAsync(account, now, ct) is { } active
            ? [PcRoomTimePointEvent.Definition.DetailedInfo(active.Configuration, "")]
            : [];

    public async ValueTask<PcRoomTimePointState?> StateAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        if (await ActiveAsync(account, now, ct) is not { } active) return null;
        return active.Rules.Project(await ReadAsync(active, account, Day(now), ct));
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
        var reward = active.Rules.Claimable(request, progress);
        if (reward is null || !await store.MarkClaimedAsync(active.Configuration.SeasonId, account, day,
                1 << request.Index, request.Action == PcRoomTimePointAction.Period, ct))
            return new(active.Rules.Project(progress));

        var mailScope = request.Action == PcRoomTimePointAction.Period ? -1 : day;
        var deliveryKey = FormattableString.Invariant(
            $"pcroom-time-point:{active.Configuration.SeasonId}:{account.Value}:{mailScope}:{request.Index}");
        await delivery.GrantByMailAsync(account, session.CharacterId, [new ItemDeliveryGrant(reward.ItemId, reward.Count)],
            active.Configuration.Title, ct, new(null, deliveryKey));
        return new(active.Rules.Project(await ReadAsync(active, account, day, ct)), Claimed: true);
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
            || rules.Effective(frozen) is not { } effective)
            return null;
        return new(configuration, effective);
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
            await store.AccrueAsync(configuration.SeasonId, account, day, from, segmentEnd, active.Rules.DailyLimit, ct);
            from = segmentEnd;
        }
    }

    private long Day(DateTimeOffset now) => reset.PeriodStart(now).ToUnixTimeMilliseconds();

    private ValueTask<PcRoomTimePointProgress> ReadAsync(ActivePeriod active, AccountId account, long day, CancellationToken ct) =>
        store.ProgressAsync(active.Configuration.SeasonId, account, day, active.Rules.DailyLimit, ct);

    private sealed record ActivePeriod(EventConfiguration Configuration, PcRoomTimePointRule Rules);
}
