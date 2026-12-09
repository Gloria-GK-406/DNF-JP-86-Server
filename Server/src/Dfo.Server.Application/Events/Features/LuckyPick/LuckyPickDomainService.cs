using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyPickDomainService(IEventPersistence events, IEventManagementDomainService management,
    ILuckyPickPersistence store, ILotteryRandomSource random,
    IItemDeliveryDomainService delivery, ISelectedSessionDomainService sessions, IChannelEntryDomainService channels,
    ICharacterActivityAdmission admission, LuckyPickRuleService ruleService) : ILuckyPickDomainService
{
    public async ValueTask RecordLoginAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        if (account.Value <= 0 || (await ActiveAsync(at, ct).ConfigureAwait(false))?.Rules.EarnedChances != true)
            return;

        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(at, ct).ConfigureAwait(false) is not { Rules.EarnedChances: true } active) return;
        var day = ruleService.GameDay(at);
        var season = active.Configuration.SeasonId;
        var state = await store.ReadDayAsync(season, account, day, ct).ConfigureAwait(false) ?? new(false, 0);
        if (!state.LoggedIn)
            await store.SaveDayAsync(season, account, day, state with { LoggedIn = true }, ct).ConfigureAwait(false);
    }

    public async ValueTask RecordClearAsync(AccountId account, Guid runId, int dungeonId, int level,
        DateTimeOffset at, CancellationToken ct)
    {
        if (account.Value <= 0 || runId == Guid.Empty
            || (await ActiveAsync(at, ct).ConfigureAwait(false))?.Rules.EarnedChances != true
            || !await ruleService.IsRecommendedAsync(dungeonId, level, ct).ConfigureAwait(false))
            return;

        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(at, ct).ConfigureAwait(false) is not { Rules.EarnedChances: true } active) return;
        var day = ruleService.GameDay(at);
        var season = active.Configuration.SeasonId;
        var state = await store.ReadDayAsync(season, account, day, ct).ConfigureAwait(false) ?? new(false, 0);
        if (!active.Rules.CanEarnFromClear(day, state.RecommendedClears)
            || !await events.TryRecordConsumedRunAsync(LuckyPickActivity.EventId, season, account, runId, ct).ConfigureAwait(false))
            return;

        await store.SaveDayAsync(season, account, day, state with { RecommendedClears = state.RecommendedClears + 1 }, ct)
            .ConfigureAwait(false);
    }

    public async ValueTask<LuckyPickBoard?> ReadAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (account.Value <= 0 || configuration is not { } active) return null;
        var (day, week) = ruleService.Calendar(at);
        var rows = await store.ReadAsync(active.Configuration.SeasonId, account, week, ct).ConfigureAwait(false);
        return await BoardAsync(active.Rules, active.Configuration.SeasonId, account, day, rows, ct).ConfigureAwait(false);
    }

    public async ValueTask<LuckyPickDraw> PickAsync(SelectedSessionIdentity session, ushort key, DateTimeOffset at, CancellationToken ct)
    {
        if (!ruleService.IsCellOnBoard(key) || !sessions.IsInWorld(session))
            return new(null, null, false);
        var channel = await channels.ResolveAsync(session.ListenerPort, ct).ConfigureAwait(false);
        if (channel.Kind != ChannelEntryKind.General || admission.Conflict(ActivityAdmission.TownItemAction, session) is not null)
            return new(null, null, false);

        // Read configuration and progress after acquiring the same database write lock used by GM changes.
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (configuration is not { } active) return new(null, null, false);
        var (day, week) = ruleService.Calendar(at);
        var season = active.Configuration.SeasonId;
        var account = session.AccountId;
        var rows = await store.ReadAsync(season, account, week, ct).ConfigureAwait(false);
        var board = await BoardAsync(active.Rules, season, account, day, rows, ct).ConfigureAwait(false);
        var existing = board.Revealed.FirstOrDefault(cell => cell.Key == key);
        if (existing is not null) return new(board, existing, false);
        if (board.Remaining == 0) return new(board, null, false);

        var misses = rows.LastOrDefault()?.MissesAfter ?? 0;
        var (prize, missesAfter) = active.Rules.Draw(misses, random);
        var cell = new LuckyPickCell(key, prize.ItemId);
        var mailKey = FormattableString.Invariant($"lucky-pick:{season}:{account.Value}:{week.DayNumber}:{key}");
        var receipt = await delivery.GrantByMailAsync(account, session.CharacterId, [new(prize.ItemId, prize.Count)],
            active.Configuration.Title, ct, new(MailDeliveryKey: mailKey)).ConfigureAwait(false);
        if (receipt.MailedCount != prize.Count || receipt.MailIds.Count != 1)
            throw new InvalidDataException("Lucky pick prize was not delivered in one mail.");

        await store.InsertAsync(season, account, week, new(cell, day, rows.Count + 1, missesAfter), ct).ConfigureAwait(false);
        return new(board with { Remaining = board.Remaining - 1, Revealed = [.. board.Revealed, cell] }, cell, true);
    }

    private async ValueTask<(EventConfiguration Configuration, LuckyPickRules Rules)?> ActiveAsync(
        DateTimeOffset at, CancellationToken ct)
    {
        if (!await management.IsOpenAsync<LuckyPickEvent>(at, ct).ConfigureAwait(false)) return null;
        var c = await events.ConfigurationAsync(LuckyPickEvent.Definition.EventId, ct).ConfigureAwait(false);
        return c is not null && ruleService.ReadSeason(c) is { } rules
            ? (c, rules)
            : null;
    }

    private async ValueTask<LuckyPickBoard> BoardAsync(LuckyPickRules rules, string season, AccountId account,
        DateOnly day, IReadOnlyList<LuckyPickDrawRecord> rows, CancellationToken ct)
    {
        var progress = rules.EarnedChances ? await store.ReadDayAsync(season, account, day, ct).ConfigureAwait(false) : null;
        return ruleService.ProjectBoard(rules, day, progress, rows);
    }
}
