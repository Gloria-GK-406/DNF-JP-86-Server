using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class PairPuzzleDomainService(IEventPersistence events, IEventManagementDomainService management,
    IPairPuzzlePersistence store, PairPuzzleRuleService rules, IDailyResetRuleService reset,
    ICharacterDomainService characters, IItemDeliveryDomainService delivery)
    : IPairPuzzleDomainService
{
    public async ValueTask<PairPuzzleState?> StateAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct) =>
        await ReadPlayerAsync(session, now, ct).ConfigureAwait(false) is { } play ? PairPuzzleRuleService.Project(play.Board, play.Progress) : null;

    public async ValueTask RecordLoginAsync(AccountId account, int level, DateTimeOffset now, CancellationToken ct)
    {
        if (account.Value <= 0) return;
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ReadEventAsync(now, ct).ConfigureAwait(false) is not { } active
            || !PairPuzzleRuleService.Eligible(active.Definition, level)) return;

        var play = await ReadProgressAsync(active, account, now, ct).ConfigureAwait(false);
        if (PairPuzzleRuleService.ApplyLogin(play.Progress) is { } next)
            await store.SaveAsync(play.Season, account, next, ct).ConfigureAwait(false);
    }

    public async ValueTask<bool> RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset now,
        CancellationToken ct)
    {
        if (run == Guid.Empty || account.Value <= 0) return false;
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ReadEventAsync(now, ct).ConfigureAwait(false) is not { } active
            || !PairPuzzleRuleService.Eligible(active.Definition, level)
            || !await rules.RecommendedAsync(dungeonId, level, ct).ConfigureAwait(false)) return false;

        var play = await ReadProgressAsync(active, account, now, ct).ConfigureAwait(false);
        if (!await events.TryRecordConsumedRunAsync(PairPuzzleEvent.Definition.EventId, play.Season, account, run, ct).ConfigureAwait(false))
            return false;

        await store.SaveAsync(play.Season, account, PairPuzzleRuleService.ApplyClear(play.Progress), ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<PairPuzzleResult> ChooseAsync(SelectedSessionIdentity session, PairPuzzleSelection selection,
        DateTimeOffset now, CancellationToken ct)
    {
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ReadPlayerAsync(session, now, ct).ConfigureAwait(false) is not { } play) return new(null);
        if (PairPuzzleRuleService.Choose(play.Board, play.Progress, selection) is not { } decision)
            return new(PairPuzzleRuleService.Project(play.Board, play.Progress));

        await store.SaveAsync(play.Season, session.AccountId, decision.Progress, ct).ConfigureAwait(false);
        return new(PairPuzzleRuleService.Project(play.Board, decision.Progress), Accepted: true, Matched: decision.Matched);
    }

    public async ValueTask<PairPuzzleResult> RedeemAsync(SelectedSessionIdentity session, ushort points, DateTimeOffset now,
        CancellationToken ct)
    {
        await events.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ReadPlayerAsync(session, now, ct).ConfigureAwait(false) is not { } play) return new(null);
        if (PairPuzzleRuleService.Redeem(play.Definition, play.Progress, points) is not { } decision)
            return new(PairPuzzleRuleService.Project(play.Board, play.Progress));

        await store.SaveAsync(play.Season, session.AccountId, decision.Progress, ct).ConfigureAwait(false);
        var deliveryReceipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId,
            [decision.Grant], "翻牌配对奖励", ct).ConfigureAwait(false);
        if (deliveryReceipt.MailedCount != decision.Grant.Count || deliveryReceipt.MailIds.Count != 1)
            throw new InvalidOperationException("The pair puzzle reward was not delivered to the mailbox.");
        return new(PairPuzzleRuleService.Project(play.Board, decision.Progress), Accepted: true);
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
        if (!await management.IsOpenAsync<PairPuzzleEvent>(now, ct).ConfigureAwait(false)
            || await events.ConfigurationAsync(PairPuzzleEvent.Definition.EventId, ct).ConfigureAwait(false) is not { StartsAt: { } start } configuration)
            return null;
        var definition = await rules.ReadOpenDefinitionAsync(configuration, ct).ConfigureAwait(false);
        return new(configuration.SeasonId, reset.PeriodStart(start), definition);
    }

    private async ValueTask<Play> ReadProgressAsync(OpenEvent active, AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        var period = reset.PeriodStart(now);
        var saved = await store.ReadAsync(active.Season, account, ct).ConfigureAwait(false);
        var (board, progress) = PairPuzzleRuleService.ForDay(active.Definition, active.FirstDay, period, saved);
        return new(active.Season, active.Definition, board, progress);
    }

    private sealed record OpenEvent(string Season, DateTimeOffset FirstDay, PairPuzzleDefinition Definition);
    private sealed record Play(string Season, PairPuzzleDefinition Definition, PairPuzzleBoard Board, PairPuzzleProgress Progress);
}
