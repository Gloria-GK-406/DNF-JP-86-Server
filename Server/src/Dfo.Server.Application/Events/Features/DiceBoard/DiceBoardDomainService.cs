using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class DiceBoardDomainService(IEventPersistence events, IEventManagementDomainService management,
    IDiceBoardPersistence store, ITownAreaDomainService towns, ICharacterRosterDomainService characters,
    ICharacterFatigueDomainService fatigue, IDailyResetRuleService days, IMailboxDomainService mailbox, TimeProvider clock)
    : IDiceBoardDomainService
{
    public async ValueTask<DiceBoardResult> PlayAsync(SelectedSessionIdentity player, DiceBoardAction action,
        string? turnCode, CancellationToken ct)
    {
        if (action == DiceBoardAction.Help) return new(DiceBoardStatus.Help);
        if (towns.Find(player.CharacterId)?.Session != player) return new(DiceBoardStatus.TownOnly);

        var now = clock.GetUtcNow();
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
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
            if (consumed >= 90) break;
        }
        var allowance = 2 + 2 * (int)(Math.Clamp(consumed, 0, 90) / 30);
        DiceBoardView View(DiceBoardProgress current) => new(current.Position, current.Laps,
            Math.Max(0, allowance - current.UsedRolls), current.BonusSession is not null,
            FormattableString.Invariant($"{configuration.Revision}.{current.GameDay}.{current.Turn}"));

        var view = View(progress);
        if (action == DiceBoardAction.Show)
        {
            if (progress != saved) await store.SaveAsync(account, season, progress, ct).ConfigureAwait(false);
            return new(DiceBoardStatus.Ready, view);
        }
        if (saved is null) return new(DiceBoardStatus.Help);
        if (!string.Equals(turnCode, view.TurnCode, StringComparison.Ordinal)) return new(DiceBoardStatus.StaleTurn, view);
        if (view.Rolls == 0 && !view.Bonus) return new(DiceBoardStatus.NoRolls, view);

        var rewards = DiceBoardRewards.Read(configuration.Parameters);
        var (next, result) = Advance(progress, session, rewards, Random.Shared.Next(1, 7), Random.Shared.Next(1, 7));
        if (result.MailedGold > 0)
        {
            var key = FormattableString.Invariant($"dice-board:{season}:{account.Value}:{next.Turn}");
            var reward = MailBuilder.FromSystem(player.CharacterId).WithText("骰子棋盘奖励", "本次投骰获得的金币。")
                .ExpiresAt(now.AddDays(7)).WithDeliveryKey(key).AddGold(result.MailedGold).Build();
            await mailbox.SendAsync(reward, ct).ConfigureAwait(false);
        }
        await store.SaveAsync(account, season, next, ct).ConfigureAwait(false);
        return new(DiceBoardStatus.Rolled, View(next), result);
    }

    internal static (DiceBoardProgress Progress, DiceBoardRoll Result) Advance(DiceBoardProgress progress,
        string session, DiceBoardRewards rewards, int first, int second)
    {
        var distance = progress.Position + first + second;
        var completedLap = distance >= DiceBoardLayout.Tiles.Length;
        var position = distance % DiceBoardLayout.Tiles.Length;
        var tile = DiceBoardLayout.Tiles[position];
        var gold = (tile == DiceBoardTile.Gold ? rewards.TileGold : 0) + (completedLap ? rewards.LapGold : 0);
        var usingBonus = progress.BonusSession is not null;
        var additionalRoll = !usingBonus && (first == second || tile == DiceBoardTile.ExtraRoll);
        var next = progress with
        {
            Position = tile == DiceBoardTile.StepBack ? position - 1 : position,
            Laps = progress.Laps + (completedLap ? 1 : 0),
            UsedRolls = progress.UsedRolls + (usingBonus ? 0 : 1),
            BonusSession = additionalRoll ? session : null,
            Turn = progress.Turn + 1,
        };
        return (next, new(first, second, tile, completedLap, gold));
    }
}
