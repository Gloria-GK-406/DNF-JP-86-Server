using System.Numerics;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyBalloonDomainService(IEventPersistence events, ManagedEventConfigurationDomainService configurations,
    ILuckyBalloonPersistence progress, LuckyBalloonRuleService rules,
    IItemDeliveryDomainService delivery, ITownAreaDomainService town,
    ICharacterActivityAdmission admission)
    : ILuckyBalloonDomainService
{
    private const int WeeklyResetLimit = LuckyBalloonEvent.WeeklyResetLimit;

    public async ValueTask<LuckyBalloonState?> StateAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (configuration is null) return null;
        var current = await ProgressAsync(account, configuration.SeasonId, at, ct).ConfigureAwait(false);
        return Snapshot(account, configuration.SeasonId, current, LuckyBalloonParameters.Parse(configuration.Parameters));
    }

    public async ValueTask RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (configuration is null || run == Guid.Empty
            || !await rules.IsRecommendedAsync(dungeonId, level, ct).ConfigureAwait(false))
            return;

        var parameters = LuckyBalloonParameters.Parse(configuration.Parameters);
        var current = await ProgressAsync(account, configuration.SeasonId, at, ct).ConfigureAwait(false);
        var earn = current.DailyClears < parameters.DailyDartClears;
        var maxClears = WeeklyResetLimit * parameters.ClearsPerReset;
        if (!await events.TryRecordConsumedRunAsync(LuckyBalloonEvent.Definition.EventId, configuration.SeasonId, account, run, ct)
            .ConfigureAwait(false)) return;
        if (!earn && current.WeeklyClears >= maxClears) return;

        await progress.SaveAsync(account, configuration.SeasonId, current with
        {
            DailyClears = current.DailyClears + (earn ? 1 : 0),
            WeeklyClears = current.WeeklyClears < maxClears ? current.WeeklyClears + 1 : current.WeeklyClears,
            Darts = earn ? [.. current.Darts.Select(count => count + parameters.DartsPerColorPerClear)] : current.Darts,
        }, ct).ConfigureAwait(false);
    }

    public async ValueTask<LuckyBalloonResult> PlayAsync(SelectedSessionIdentity player, LuckyBalloonAction action,
        DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (configuration is null) return new(LuckyBalloonOutcome.Closed);
        if (town.Find(player.CharacterId)?.Session != player || admission.Conflict(ActivityAdmission.TownItemAction, player) is not null)
            return new(LuckyBalloonOutcome.NotInTown);

        var season = configuration.SeasonId;
        var account = player.AccountId;
        var parameters = LuckyBalloonParameters.Parse(configuration.Parameters);
        var current = await ProgressAsync(account, season, at, ct).ConfigureAwait(false);
        var board = new LuckyBalloonBoard(account, season, current.Week, current.Resets);
        var state = Snapshot(account, season, current, parameters, board);
        if (action.Kind == LuckyBalloonActionKind.Status) return new(LuckyBalloonOutcome.Status, state);
        if (action.Kind == LuckyBalloonActionKind.Reset)
        {
            if (current.Resets >= WeeklyResetLimit || current.WeeklyClears < (current.Resets + 1) * parameters.ClearsPerReset
                || current.Popped == 0)
                return new(LuckyBalloonOutcome.ResetUnavailable, state);
            current = current with { Resets = current.Resets + 1, Popped = 0 };
            await progress.SaveAsync(account, season, current, ct).ConfigureAwait(false);
            return new(LuckyBalloonOutcome.Reset, Snapshot(account, season, current, parameters));
        }

        var color = action.Color;
        if (action.Kind != LuckyBalloonActionKind.Throw || color is < 0 or > 3)
            return new(LuckyBalloonOutcome.Invalid, state);
        if (current.Darts[color] == 0) return new(LuckyBalloonOutcome.NoDart, state);
        var hits = board.Throw(current.Popped, color);
        if (hits == 0) return new(LuckyBalloonOutcome.NoTarget, state);

        var popped = current.Popped | hits;
        var completed = board.CompletedColors(popped) - board.CompletedColors(current.Popped);
        current = current with { Popped = popped, Darts = current.Darts.SetItem(color, current.Darts[color] - 1) };
        await progress.SaveAsync(account, season, current, ct).ConfigureAwait(false);
        if (completed > 0)
            await delivery.DeliverAsync(account, player.CharacterId,
                [new(parameters.RewardItemId, checked(completed * parameters.RewardCountPerColor))],
                configuration.Title, ct, ItemDeliveryMode.MailOnly).ConfigureAwait(false);
        return new(LuckyBalloonOutcome.Hit, Snapshot(account, season, current, parameters, board), BitOperations.PopCount(hits), completed);
    }

    private async ValueTask<EventConfiguration?> ActiveAsync(DateTimeOffset at, CancellationToken ct)
    {
        var definition = LuckyBalloonEvent.Definition;
        var configuration = await configurations.ReadAsync(definition, ct).ConfigureAwait(false);
        var registered = configurations.Find(definition.EventId) ?? throw new InvalidOperationException("Lucky balloon is not registered.");
        return await configurations.IsOpenAsync(registered, configuration, at, ct).ConfigureAwait(false) ? configuration : null;
    }

    private async ValueTask<LuckyBalloonProgress> ProgressAsync(AccountId account, string season, DateTimeOffset at, CancellationToken ct) =>
        rules.CurrentProgress(await progress.ReadAsync(account, season, ct).ConfigureAwait(false), at);

    private static LuckyBalloonState Snapshot(AccountId account, string season, LuckyBalloonProgress progress,
        LuckyBalloonParameters parameters, LuckyBalloonBoard? board = null) =>
        new(progress.Darts, (board ?? new(account, season, progress.Week, progress.Resets)).Cells(progress.Popped),
            progress.WeeklyClears, progress.Resets, parameters.ClearsPerReset, WeeklyResetLimit);
}
