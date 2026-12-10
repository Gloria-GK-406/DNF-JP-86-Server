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
        return active.Rule.Project(current);
    }

    public async ValueTask<bool> RecordClearAsync(AccountId account, CharacterId character, Guid run, int dungeon,
        int level, DateTimeOffset now, CancellationToken ct)
    {
        if (account.Value <= 0 || character.Value <= 0 || run == Guid.Empty || !rules.MeetsMinimumLevel(level))
            return false;
        await events.AcquireWriteAsync(ct);
        if (await ActiveAsync(now, ct) is not { } active
            || !await rules.IsRecommendedAsync(dungeon, level, ct))
            return false;

        var key = Key(active.Configuration, account);
        var day = reset.PeriodDay(now);
        var current = await progress.ReadAsync(key, day, ct);
        var decision = active.Rule.OnClear(current);
        if (!decision.ConsumeRun || !await progress.ConsumeRunAsync(key, run, ct) || decision.Day is not { } update)
            return false;

        await progress.SaveDayAsync(key, day, update.RecommendedClears, update.Attended, ct);
        if (update.Reward is { } reward)
            await SendRewardAsync(account, character, reward, active.Configuration.Title, ct);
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
        if (active.Rule.NextClaim(current) is not { } claim || !await progress.ClaimStageAsync(key, claim.Stage, ct))
            return false;

        await SendRewardAsync(account, character, claim.Reward, active.Configuration.Title, ct);
        return true;
    }

    private async ValueTask<(EventConfiguration Configuration, DailyAttendanceRule Rule)?> ActiveAsync(
        DateTimeOffset now, CancellationToken ct)
    {
        var definition = DailyAttendanceEvent.Definition;
        var configuration = await events.ConfigurationAsync(definition.EventId, ct) ?? definition.InitialConfiguration;
        if (!periods.IsActive(configuration, now)) return null;
        var (rule, _, _) = await rules.ReadAsync(configuration.State, ct);
        return rule is null ? null : (configuration, rule);
    }

    private static DailyAttendanceKey Key(EventConfiguration configuration, AccountId account) =>
        new(DailyAttendanceEvent.Definition.EventId, configuration.SeasonId, account);

    private async ValueTask SendRewardAsync(AccountId account, CharacterId character, AttendanceReward reward, string title,
        CancellationToken ct) =>
        await delivery.GrantByMailAsync(account, character, [new ItemDeliveryGrant(reward.ItemId, reward.Count)],
            title, ct);
}
