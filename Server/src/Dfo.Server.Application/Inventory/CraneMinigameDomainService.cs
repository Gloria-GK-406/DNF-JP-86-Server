using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class CraneMinigameDomainService(CraneMinigameRuleService rules,
    ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService charactersInWorld,
    ICharacterDomainService characters, IMaterialConsumptionDomainService inventory, IItemDeliveryDomainService items,
    IDomainTransactionAccessor transactions, TimeProvider clock) : ICraneMinigameDomainService, ITownAreaChangeObserver
{
    private readonly Dictionary<SelectedSessionIdentity, MachineState> rounds = [];

    public byte? ReadExchangeIndex() => rules.Exchange()?.Index;

    public async ValueTask<CraneStartResult?> StartAsync(SelectedSessionIdentity session, BusinessSlot source, CancellationToken ct)
    {
        GameplayWriteAssertion.Writing(nameof(StartAsync));
        var now = clock.GetUtcNow();
        if (!AtCrane(session) || !CraneMinigameRuleService.AllowsLevel(
            (await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false))?.Level))
            return null;

        var current = rounds.GetValueOrDefault(session);
        var retired = LiveRetired(current, now);
        // A21 sends no pickup when it finds no target. A fresh, paid start abandons that round.
        // Pickup has no round ID, so keep its indices out of new boards until it would have expired.
        if (current?.Active is { } previous && previous.ExpiresAt > now)
            foreach (var prize in previous.Board) retired[prize.Index] = previous.ExpiresAt;
        if (await rules.CreateBoardAsync(retired, ct).ConfigureAwait(false) is not { } offer)
            return null;
        var debit = await inventory.ConsumeAsync(session, [new(source, offer.Definition.CoinId, offer.Definition.CoinCost)], ct)
            .ConfigureAwait(false);
        if (!debit.Success) return null;

        // Freeze the chance rolls inside the paid round so a failed delivery can retry without rerolling.
        var winningIndices = offer.Board.Where(CraneMinigameRuleService.Hit).Select(prize => prize.Index).ToHashSet();
        Stage(session, new(new(Guid.NewGuid(), offer.Board, winningIndices, now + CraneMinigameRuleService.RoundLifetime), retired));
        return new(debit.Debits.Single(), offer.Board);
    }

    public async ValueTask<CranePickupAttempt> PickupAsync(SelectedSessionIdentity session, ushort prizeIndex, uint itemId, CancellationToken ct)
    {
        GameplayWriteAssertion.Writing(nameof(PickupAsync));
        if (!AtCrane(session) || !rounds.TryGetValue(session, out var state)) return default;
        var now = clock.GetUtcNow();
        if (state.Retired.TryGetValue(prizeIndex, out var expires) && expires > now)
            return new(null, Superseded: true);
        if (state.Active is not { } round) return default;
        if (round.ExpiresAt <= now)
        {
            Finish(session, state, now);
            return default;
        }
        var prize = round.Board.SingleOrDefault(candidate => candidate.Index == prizeIndex && candidate.ItemId == itemId);
        if (prize is null) return default;

        if (!round.WinningIndices.Contains(prize.Index))
        {
            Finish(session, state, now);
            return default;
        }

        await items.GrantByMailAsync(session.AccountId, session.CharacterId, [new(prize.ItemId, prize.Count)],
            "娃娃机奖励", ct, new(MailDeliveryKey: $"crane:{round.Id:N}") { NotifyOnline = true }).ConfigureAwait(false);
        Finish(session, state, now);
        return new(new(prize.ItemId, prize.Count));
    }

    private bool AtCrane(SelectedSessionIdentity session) => sessions.IsInWorld(session)
        && CraneMinigameRuleService.AllowsArea(charactersInWorld.StandingOf(session)?.Area);

    private static Dictionary<ushort, DateTimeOffset> LiveRetired(MachineState? state, DateTimeOffset now) =>
        state?.Retired.Where(entry => entry.Value > now).ToDictionary() ?? [];

    private void Finish(SelectedSessionIdentity session, MachineState state, DateTimeOffset now)
    {
        var retired = LiveRetired(state, now);
        Stage(session, retired.Count == 0 ? null : new(null, retired));
    }

    private void Stage(SelectedSessionIdentity session, MachineState? next)
    {
        var transaction = transactions.Current ?? throw new InvalidOperationException("Crane rounds require a transaction.");
        transaction.Enlist(this, () => new Change(this)).Rounds[session] = next;
    }

    internal bool HasState(SelectedSessionIdentity session) => rounds.ContainsKey(session);

    internal void Abandon(SelectedSessionIdentity session)
    {
        GameplayWriteAssertion.Writing(nameof(Abandon));
        rounds.Remove(session);
    }

    void ITownAreaChangeObserver.Changed(SelectedSessionIdentity session) => Abandon(session);

    private sealed record Round(Guid Id, CranePrize[] Board, HashSet<ushort> WinningIndices, DateTimeOffset ExpiresAt);
    private sealed record MachineState(Round? Active, IReadOnlyDictionary<ushort, DateTimeOffset> Retired);

    private sealed class Change(CraneMinigameDomainService owner) : ITransactionParticipant
    {
        internal Dictionary<SelectedSessionIdentity, MachineState?> Rounds { get; } = [];
        public bool CommitCanFail => false;
        public ValueTask PrepareAsync(CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask RollbackAsync(CancellationToken ct) => ValueTask.CompletedTask;
        public ValueTask CommitAsync(CancellationToken ct)
        {
            foreach (var (session, next) in Rounds)
            {
                if (next is null) owner.rounds.Remove(session);
                else owner.rounds[session] = next;
            }
            return ValueTask.CompletedTask;
        }
    }
}

internal sealed class CraneMinigameDepartureParticipant(CraneMinigameDomainService crane) : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralRuntime;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken ct) =>
        ValueTask.FromResult<ISessionDepartureAction?>(crane.HasState(capture.Session) ? new Abandon(crane) : null);

    private sealed class Abandon(CraneMinigameDomainService crane) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken ct)
        {
            crane.Abandon(context.Session);
            return ValueTask.CompletedTask;
        }
    }
}
