using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class DailyAttendanceDomainService(IEventPersistence events, IDailyAttendancePersistence progress,
    DailyAttendanceRuleService rules, IEventPeriodRuleService periods, IDailyResetRuleService reset,
    IItemDeliveryDomainService delivery) : IDailyAttendanceDomainService
{
    public async ValueTask<DailyAttendanceState?> StateAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        if (account.Value <= 0 || await ActiveAsync(now, ct) is not { } active)
            return null;
        var current = await progress.ReadAsync(Key(active.Configuration, account), reset.PeriodDay(now), ct);
        return new(current.AttendedDays, current.RecommendedClears,
            [.. active.Definition.CumulativeRewards.Select((reward, stage) => Step(current, reward, stage))]);
    }

    public async ValueTask<bool> RecordClearAsync(AccountId account, CharacterId character, Guid run, int dungeon,
        int level, DateTimeOffset now, CancellationToken ct)
    {
        if (account.Value <= 0 || character.Value <= 0 || run == Guid.Empty || level < DailyAttendanceRuleService.MinimumLevel)
            return false;
        await events.AcquireWriteAsync(ct);
        if (await ActiveAsync(now, ct) is not { } active
            || !await rules.IsRecommendedAsync(dungeon, level, ct))
            return false;

        var key = Key(active.Configuration, account);
        var day = reset.PeriodDay(now);
        var current = await progress.ReadAsync(key, day, ct);
        if (current.AttendedDays >= active.Definition.DailyRewards.Length
            || !await progress.ConsumeRunAsync(key, run, ct) || current.AttendedToday)
            return false;

        var clears = current.RecommendedClears + 1;
        var attended = clears >= DailyAttendanceRuleService.RequiredClears;
        await progress.SaveDayAsync(key, day, clears, attended, ct);
        if (attended)
            await SendRewardAsync(account, character, active.Definition.DailyRewards[current.AttendedDays], active.Configuration.Title, ct);
        return true;
    }

    public async ValueTask<bool> ClaimAsync(AccountId account, CharacterId character, DateTimeOffset now, CancellationToken ct)
    {
        if (account.Value <= 0 || character.Value <= 0)
            return false;
        await events.AcquireWriteAsync(ct);
        if (await ActiveAsync(now, ct) is not { } active)
            return false;

        var key = Key(active.Configuration, account);
        var current = await progress.ReadAsync(key, reset.PeriodDay(now), ct);
        var rewards = active.Definition.CumulativeRewards;
        var stage = Enumerable.Range(0, rewards.Length)
            .FirstOrDefault(index => Step(current, rewards[index], index) == DailyAttendanceRewardState.Available, -1);
        if (stage < 0 || !await progress.ClaimStageAsync(key, stage, ct))
            return false;

        await SendRewardAsync(account, character, rewards[stage], active.Configuration.Title, ct);
        return true;
    }

    private async ValueTask<(EventConfiguration Configuration, DailyAttendanceDefinition Definition)?> ActiveAsync(
        DateTimeOffset now, CancellationToken ct)
    {
        var definition = DailyAttendanceEvent.Definition;
        var configuration = await events.ConfigurationAsync(definition.EventId, ct) ?? definition.InitialConfiguration;
        if (!periods.IsActive(configuration, now)) return null;
        var (rewards, _) = await rules.ReadAsync(configuration.State, ct);
        return rewards is null ? null : (configuration, rewards);
    }

    private static DailyAttendanceKey Key(EventConfiguration configuration, AccountId account) =>
        new(DailyAttendanceEvent.Definition.EventId, configuration.SeasonId, account);

    private static DailyAttendanceRewardState Step(DailyAttendanceProgress current, AttendanceReward reward, int stage) =>
        current.HasClaimed(stage) ? DailyAttendanceRewardState.Claimed :
        current.AttendedDays >= reward.AttendanceNo ? DailyAttendanceRewardState.Available : DailyAttendanceRewardState.Locked;

    private async ValueTask SendRewardAsync(AccountId account, CharacterId character, AttendanceReward reward, string title,
        CancellationToken ct) =>
        await delivery.DeliverAsync(account, character, [new ItemDeliveryGrant(reward.ItemId, reward.Count)],
            title, ct, ItemDeliveryMode.MailOnly);
}
