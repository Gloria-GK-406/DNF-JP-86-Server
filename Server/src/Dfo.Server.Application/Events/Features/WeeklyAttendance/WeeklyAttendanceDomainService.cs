using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Mail;
namespace Dfo.Server.Application.Events;

internal sealed class WeeklyAttendanceDomainService(IEventPersistence store, IWeeklyAttendancePersistence progress, IWeeklyAttendanceRuleService rules,
    IItemDeliveryDomainService delivery, IEventPeriodRuleService periods) : IWeeklyAttendanceDomainService
{
    private static int EventId => WeeklyAttendanceEvent.Definition.EventId;
    private async ValueTask<EventConfiguration> Configuration(CancellationToken ct) =>
        await store.ConfigurationAsync(EventId, ct) ?? WeeklyAttendanceEvent.Definition.InitialConfiguration;

    public async ValueTask<WeeklyAttendanceSettings> SettingsAsync(CancellationToken ct)
    {
        var c = await Configuration(ct); var (d,error) = await rules.DefinitionAsync(c.State, ct);
        var names=new Dictionary<int,string?>();
        if (d is not null)
            foreach(var id in d.WeeklyRewards.Concat(d.CumulativeRewards).Select(r=>r.ItemId).Distinct())
                names[id]=await rules.ItemNameAsync(id,ct);
        AttendanceRewardView[] Display(AttendanceReward[] rewards)=>rewards.Select(r=>new AttendanceRewardView(r.AttendanceNo,r.ItemId,names[r.ItemId],r.Count)).ToArray();
        return new(EventId,c.Revision,c.SeasonId,d?.SourcePath ?? "event/chn_event/chn_totalattendance.evt",d is not null,error,
            d?.RequiredClears,d?.TotalWeeks,d is null ? [] : Display(d.WeeklyRewards),d is null ? [] : Display(d.CumulativeRewards));
    }
    public async ValueTask<WeeklyAttendanceState> StateAsync(AccountId account,DateTimeOffset now,CancellationToken ct)
    {
        var c=await Configuration(ct); var (d,_) = await rules.DefinitionAsync(c.State, ct);
        if (!periods.IsActive(c, now) || d is null || account.Value<=0) return WeeklyAttendanceState.Empty;
        var p=await progress.ProgressAsync(EventId,c.SeasonId,account,rules.WeekStart(now),ct);
        var clears = Math.Min(p.Clears, d.RequiredClears);
        return new(true, p.Count, clears, Math.Min(Math.Max(1, p.Count), d.TotalWeeks),
            !p.Claimed && clears == d.RequiredClears && p.Count < d.TotalWeeks, p.ClaimedAttendance);
    }
    public async ValueTask<bool> RecordClearAsync(AccountId account,Guid runId,int dungeonId,int level,DateTimeOffset now,CancellationToken ct)
    {
        await store.AcquireWriteAsync(ct);
        var configuration = await Configuration(ct);
        if (runId == Guid.Empty || account.Value <= 0 || !periods.IsActive(configuration, now)
            || (await rules.DefinitionAsync(configuration.State, ct)).Definition is not { } definition
            || !await rules.RecommendedAsync(dungeonId, level, ct))
            return false;

        return await progress.CountClearAsync(EventId, configuration.SeasonId, account, rules.WeekStart(now),
            runId, definition.RequiredClears, ct);
    }
    public async ValueTask<AttendanceClaimResult> ClaimAsync(AccountId account,CharacterId recipient,DateTimeOffset now,CancellationToken ct)
    {
        await store.AcquireWriteAsync(ct);
        var state=await StateAsync(account,now,ct);
        if (!state.CanClaim) return new(false,state);
        var c=await Configuration(ct); var d=(await rules.DefinitionAsync(c.State, ct)).Definition!;
        if (!await progress.MarkClaimedAsync(EventId,c.SeasonId,account,rules.WeekStart(now),d.RequiredClears,d.TotalWeeks,ct))
            return new(false,await StateAsync(account,now,ct));
        var no=state.AttendanceCount+1;
        var rewards=d.WeeklyRewards.Where(r=>r.AttendanceNo==no).Concat(d.CumulativeRewards.Where(r=>r.AttendanceNo==no));
        await delivery.GrantByMailAsync(account, recipient, rewards.Select(x => new ItemDeliveryGrant(x.ItemId, x.Count)).ToArray(),
            c.Title, ct);
        return new(true,await StateAsync(account,now,ct));
    }
}
