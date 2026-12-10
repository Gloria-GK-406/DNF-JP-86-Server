using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class DiceBoardDomainService(IEventPersistence events, IEventManagementDomainService management,
    IDiceBoardPersistence store, ITownAreaDomainService towns, ICharacterRosterDomainService characters,
    ICharacterFatigueDomainService fatigue, IDailyResetRuleService days, IItemDeliveryDomainService delivery, TimeProvider clock,
    DiceBoardRuleService rules, ILotteryRandomSource random)
    : IDiceBoardDomainService
{
    public async ValueTask<DiceBoardResult> PlayAsync(SelectedSessionIdentity player, DiceBoardAction action,
        string? turnCode, CancellationToken ct)
    {
        if (action == DiceBoardAction.Help) return new(DiceBoardStatus.Help);
        if (towns.Find(player.CharacterId)?.Session != player) return new(DiceBoardStatus.TownOnly);

        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        if (!await management.IsOpenAsync<DiceBoardEvent>(now, ct).ConfigureAwait(false)) return new(DiceBoardStatus.Closed);
        var configuration = (await events.ConfigurationAsync(DiceBoardEvent.Definition.EventId, ct).ConfigureAwait(false))!;
        var day = days.PeriodDay(now);
        var account = player.AccountId;
        var season = configuration.SeasonId;
        var saved = await store.ReadAsync(account, season, ct).ConfigureAwait(false);
        if (saved is not null && saved.GameDay > day.DayNumber) return new(DiceBoardStatus.Closed);

        var session = FormattableString.Invariant($"{player.ConnectionId.Value}:{player.ConnectionGeneration}:{player.CharacterId.Value}");
        var progress = saved ?? new(day.DayNumber, 0, 0, 0, 0, null);
        if (progress.GameDay != day.DayNumber)
            progress = progress with { GameDay = day.DayNumber, UsedRolls = 0, BonusSession = null };
        if (progress.BonusSession != session)
            progress = progress with { BonusSession = null };
        if (action == DiceBoardAction.Leave)
        {
            if (saved is not null)
                await store.SaveAsync(account, season, progress with { BonusSession = null, Turn = progress.Turn + 1 }, ct).ConfigureAwait(false);
            return new(DiceBoardStatus.Left);
        }

        var roster = await characters.GetAccountRosterAsync(account, ct).ConfigureAwait(false);
        var consumed = 0L;
        foreach (var character in roster.Characters)
        {
            consumed += await fatigue.ConsumedOnAsync(character.CharacterId, day, ct).ConfigureAwait(false);
            if (rules.HasEarnedAllFatigueRolls(consumed)) break;
        }
        var allowance = rules.Allowance(consumed);
        DiceBoardView View(DiceBoardProgress current) => rules.View(current, configuration.Revision, allowance);

        var view = View(progress);
        if (action == DiceBoardAction.Show)
        {
            if (progress != saved) await store.SaveAsync(account, season, progress, ct).ConfigureAwait(false);
            return new(DiceBoardStatus.Ready, view);
        }
        if (saved is null) return new(DiceBoardStatus.Help);
        if (action == DiceBoardAction.Roll && !string.Equals(turnCode, view.TurnCode, StringComparison.Ordinal)) return new(DiceBoardStatus.StaleTurn, view);
        if (view.Rolls == 0 && !view.Bonus) return new(DiceBoardStatus.NoRolls, view);

        var (next, result) = rules.Roll(configuration, progress, session, random);
        if (result.MailedGold > 0)
        {
            var key = FormattableString.Invariant($"dice-board:{season}:{account.Value}:{next.Turn}");
            var receipt = await delivery.GrantByMailAsync(account, player.CharacterId, [], "骰子棋盘奖励", ct,
                new(MailDeliveryKey: key) { MailBody = "本次投骰获得的金币。", MailExpiresAt = rules.MailExpiresAt(now), MailGold = result.MailedGold })
                .ConfigureAwait(false);
            if (receipt.MailIds.Count != 1)
                throw new InvalidDataException("Dice board payout was not delivered in one mail.");
        }
        await store.SaveAsync(account, season, next, ct).ConfigureAwait(false);
        return new(DiceBoardStatus.Rolled, View(next), result);
    }
}
