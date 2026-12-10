using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class PairPuzzleDomainService(IEventPersistence events, IPairPuzzlePersistence store, PairPuzzleRuleService rules,
    IEventPeriodRuleService periods, IDailyResetRuleService reset, ICharacterDomainService characters, IItemDeliveryDomainService delivery)
    : IPairPuzzleDomainService
{
    public async ValueTask<PairPuzzleState?> StateAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct) =>
        await ReadPlayerAsync(session, now, ct).ConfigureAwait(false) is { } play ? Project(play.Board, play.Progress) : null;

    public async ValueTask RecordLoginAsync(AccountId account, int level, DateTimeOffset now, CancellationToken ct)
    {
        if (account.Value <= 0 || await ReadEventAsync(now, ct).ConfigureAwait(false) is null) return;
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ReadEventAsync(now, ct).ConfigureAwait(false) is not { } active
            || !PairPuzzleRuleService.Eligible(active.Definition, level)) return;

        var play = await ReadProgressAsync(active, account, now, ct).ConfigureAwait(false);
        if (play.Progress.LoginClaimed) return;
        await store.SaveAsync(play.Season, account, play.Progress with
        {
            Granted = checked(play.Progress.Granted + PairPuzzleRuleService.LoginChances),
            LoginClaimed = true,
        }, ct).ConfigureAwait(false);
    }

    public async ValueTask<bool> RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset now,
        CancellationToken ct)
    {
        if (run == Guid.Empty || account.Value <= 0
            || await ReadEventAsync(now, ct).ConfigureAwait(false) is null) return false;
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ReadEventAsync(now, ct).ConfigureAwait(false) is not { } active
            || !PairPuzzleRuleService.Eligible(active.Definition, level)
            || !await rules.RecommendedAsync(dungeonId, level, ct).ConfigureAwait(false)) return false;

        var play = await ReadProgressAsync(active, account, now, ct).ConfigureAwait(false);
        if (!await events.TryRecordConsumedRunAsync(PairPuzzleEvent.Definition.EventId, play.Season, account, run, ct).ConfigureAwait(false))
            return false;

        await store.SaveAsync(play.Season, account, play.Progress with { Granted = checked(play.Progress.Granted + 1) }, ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<PairPuzzleResult> ChooseAsync(SelectedSessionIdentity session, PairPuzzleSelection selection,
        DateTimeOffset now, CancellationToken ct)
    {
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ReadPlayerAsync(session, now, ct).ConfigureAwait(false) is not { } play) return new(null);
        var progress = play.Progress;
        var side = PairPuzzleRuleService.Side;
        if (selection.FirstRow >= side || selection.FirstColumn >= side || selection.SecondRow >= side
            || selection.SecondColumn >= side || progress.Used >= progress.Granted)
            return new(Project(play.Board, progress));

        var first = selection.FirstRow * side + selection.FirstColumn;
        var second = selection.SecondRow * side + selection.SecondColumn;
        var selected = (1 << first) | (1 << second);
        if (first == second || (progress.Matched & selected) != 0) return new(Project(play.Board, progress));

        var matched = play.Board.Cards[first] == play.Board.Cards[second];
        progress = progress with { Used = progress.Used + 1 };
        if (matched)
            progress = progress with
            {
                Points = (ushort)Math.Min(ushort.MaxValue, progress.Points + PairPuzzleRuleService.PointsPerPair),
                Matched = (ushort)(progress.Matched | selected),
            };
        await store.SaveAsync(play.Season, session.AccountId, progress, ct).ConfigureAwait(false);
        return new(Project(play.Board, progress), Accepted: true, Matched: matched);
    }

    public async ValueTask<PairPuzzleResult> RedeemAsync(SelectedSessionIdentity session, ushort points, DateTimeOffset now,
        CancellationToken ct)
    {
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ReadPlayerAsync(session, now, ct).ConfigureAwait(false) is not { } play) return new(null);
        var progress = play.Progress;
        var reward = play.Definition.Rewards.SingleOrDefault(reward => reward.Points == points);
        if (reward is null || progress.Points < points) return new(Project(play.Board, progress));

        progress = progress with { Points = (ushort)(progress.Points - points) };
        await store.SaveAsync(play.Season, session.AccountId, progress, ct).ConfigureAwait(false);
        var deliveryReceipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId,
            [new ItemDeliveryGrant(reward.ItemId, 1)], "翻牌配对奖励", ct).ConfigureAwait(false);
        if (deliveryReceipt.MailedCount != 1 || deliveryReceipt.MailIds.Count != 1)
            throw new InvalidOperationException("The pair puzzle reward was not delivered to the mailbox.");
        return new(Project(play.Board, progress), Accepted: true);
    }

    private async ValueTask<Play?> ReadPlayerAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (session.AccountId.Value <= 0 || await ReadEventAsync(now, ct).ConfigureAwait(false) is not { } active
            || await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } progress
            || !PairPuzzleRuleService.Eligible(active.Definition, progress.Level)) return null;
        return await ReadProgressAsync(active, session.AccountId, now, ct).ConfigureAwait(false);
    }

    private async ValueTask<OpenEvent?> ReadEventAsync(DateTimeOffset now, CancellationToken ct)
    {
        var configuration = await events.ConfigurationAsync(PairPuzzleEvent.Definition.EventId, ct).ConfigureAwait(false);
        if (configuration?.StartsAt is not { } start || !periods.IsActive(configuration, now)) return null;
        var (definition, _) = await rules.ReadAsync(configuration, ct).ConfigureAwait(false);
        return definition is null ? null : new(configuration.SeasonId, reset.PeriodStart(start), definition);
    }

    private async ValueTask<Play> ReadProgressAsync(OpenEvent active, AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        var period = reset.PeriodStart(now);
        var day = period.ToUnixTimeSeconds();
        var board = active.Definition.Boards[(period - active.FirstDay).Days % active.Definition.Boards.Length];
        var saved = await store.ReadAsync(active.Season, account, ct).ConfigureAwait(false);
        var progress = saved?.Day == day ? saved : new PairPuzzleProgress(day, active.Definition.DailyFreeChances, 0, saved?.Points ?? 0, 0);
        return new(active.Season, active.Definition, board, progress);
    }

    private static PairPuzzleState Project(PairPuzzleBoard board, PairPuzzleProgress progress) => new(board.Id,
        [.. board.Cards.Where((_, index) => (progress.Matched & (1 << index)) != 0).Distinct().Order()],
        (ushort)Math.Min(ushort.MaxValue, progress.Granted - progress.Used), progress.Points);

    private sealed record OpenEvent(string Season, DateTimeOffset FirstDay, PairPuzzleDefinition Definition);
    private sealed record Play(string Season, PairPuzzleDefinition Definition, PairPuzzleBoard Board, PairPuzzleProgress Progress);
}
