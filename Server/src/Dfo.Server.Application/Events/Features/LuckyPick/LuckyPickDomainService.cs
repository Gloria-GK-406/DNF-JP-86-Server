using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyPickDomainService(IEventPersistence events, IEventManagementDomainService management,
    ILuckyPickPersistence store, IDailyResetRuleService reset, ILotteryRandomSource random,
    IItemDeliveryDomainService delivery, ISelectedSessionDomainService sessions, IChannelEntryDomainService channels,
    ICharacterActivityAdmission admission) : ILuckyPickDomainService
{
    public async ValueTask<LuckyPickBoard?> ReadAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (account.Value <= 0 || configuration is not { } active) return null;
        var (day, week) = Calendar(at);
        var rows = await store.ReadAsync(active.Configuration.SeasonId, account, week, ct).ConfigureAwait(false);
        return Board(active.Rules, day, rows);
    }

    public async ValueTask<LuckyPickDraw> PickAsync(SelectedSessionIdentity session, ushort key, DateTimeOffset at, CancellationToken ct)
    {
        if (key >= LuckyPickRules.CellCount || !sessions.IsInWorld(session))
            return new(null, null, false);
        var channel = await channels.ResolveAsync(session.ListenerPort, ct).ConfigureAwait(false);
        if (channel.Kind != ChannelEntryKind.General || admission.Conflict(ActivityAdmission.TownItemAction, session) is not null)
            return new(null, null, false);

        // Read configuration and progress after acquiring the same database write lock used by GM changes.
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        var configuration = await ActiveAsync(at, ct).ConfigureAwait(false);
        if (configuration is not { } active) return new(null, null, false);
        var (day, week) = Calendar(at);
        var season = active.Configuration.SeasonId;
        var account = session.AccountId;
        var rows = await store.ReadAsync(season, account, week, ct).ConfigureAwait(false);
        var board = Board(active.Rules, day, rows);
        var existing = board.Revealed.FirstOrDefault(cell => cell.Key == key);
        if (existing is not null) return new(board, existing, false);
        if (board.Remaining == 0) return new(board, null, false);

        var misses = rows.LastOrDefault()?.MissesAfter ?? 0;
        var prize = active.Rules.Draw(misses, random);
        var cell = new LuckyPickCell(key, prize.ItemId);
        var missesAfter = prize == active.Rules.Prizes[^1] ? 0 : misses + 1;
        var mailKey = FormattableString.Invariant($"lucky-pick:{season}:{account.Value}:{week.DayNumber}:{key}");
        var receipt = await delivery.GrantByMailAsync(account, session.CharacterId, [new(prize.ItemId, prize.Count)],
            active.Configuration.Title, ct, new(MailDeliveryKey: mailKey)).ConfigureAwait(false);
        if (receipt.MailedCount != prize.Count || receipt.MailIds.Count != 1)
            throw new InvalidDataException("Lucky pick prize was not delivered in one mail.");

        await store.InsertAsync(season, account, week, new(cell, day, rows.Count + 1, missesAfter), ct).ConfigureAwait(false);
        return new(new(board.Remaining - 1, [.. board.Revealed, cell]), cell, true);
    }

    private async ValueTask<(EventConfiguration Configuration, LuckyPickRules Rules)?> ActiveAsync(
        DateTimeOffset at, CancellationToken ct)
    {
        if (!await management.IsOpenAsync<LuckyPickEvent>(at, ct).ConfigureAwait(false)) return null;
        var c = await events.ConfigurationAsync(LuckyPickEvent.Definition.EventId, ct).ConfigureAwait(false);
        return c is not null && LuckyPickEvent.FrozenRules(c) is { IsValid: true } rules
            ? (c, rules)
            : null;
    }

    private (DateOnly Day, DateOnly Week) Calendar(DateTimeOffset at)
    {
        var day = reset.PeriodDay(at);
        var daysSinceWednesday = ((int)day.DayOfWeek - (int)DayOfWeek.Wednesday + 7) % 7;
        return (day, day.AddDays(-daysSinceWednesday));
    }

    private static LuckyPickBoard Board(LuckyPickRules rules, DateOnly day, IReadOnlyList<LuckyPickDrawRecord> rows) =>
        new(Math.Min(LuckyPickRules.CellCount - rows.Count, Math.Max(0, rules.DailyDraws - rows.Count(r => r.Day == day))),
            rows.Select(r => r.Cell).ToArray());
}
