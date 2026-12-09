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

internal sealed class CraneMinigameDomainService(CraneMinigameRules rules,
    ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService charactersInWorld,
    ICharacterDomainService characters, IMaterialConsumptionDomainService inventory, IItemDeliveryDomainService items,
    IDomainTransactionAccessor transactions, TimeProvider clock) : ICraneMinigameDomainService, ITownAreaChangeObserver
{
    private readonly Dictionary<SelectedSessionIdentity, Round> rounds = [];

    public async ValueTask<CraneStartResult?> StartAsync(SelectedSessionIdentity session, BusinessSlot source, CancellationToken ct)
    {
        GameplayWriteAssertion.Writing(nameof(StartAsync));
        var now = clock.GetUtcNow();
        if (!AtCrane(session) || rounds.TryGetValue(session, out var current) && current.ExpiresAt > now
            || await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { Level: >= 79 }
            || await rules.CreateBoardAsync(ct).ConfigureAwait(false) is not { } offer)
            return null;
        var debit = await inventory.ConsumeAsync(session, [new(source, offer.Definition.CoinId, offer.Definition.CoinCost)], ct)
            .ConfigureAwait(false);
        if (!debit.Success) return null;

        // Freeze the chance rolls inside the paid round so a failed delivery can retry without rerolling.
        var winningIndices = offer.Board.Where(CraneMinigameRules.Hit).Select(prize => prize.Index).ToHashSet();
        Stage(session, new(Guid.NewGuid(), offer.Board, winningIndices, now + CraneMinigameRules.RoundLifetime));
        return new(debit.Debits.Single(), offer.Board);
    }

    public async ValueTask<CranePickupResult?> PickupAsync(SelectedSessionIdentity session, ushort prizeIndex, uint itemId, CancellationToken ct)
    {
        GameplayWriteAssertion.Writing(nameof(PickupAsync));
        if (!AtCrane(session) || !rounds.TryGetValue(session, out var round)) return null;
        if (round.ExpiresAt <= clock.GetUtcNow())
        {
            Stage(session, null);
            return null;
        }
        var prize = round.Board.SingleOrDefault(candidate => candidate.Index == prizeIndex && candidate.ItemId == itemId);
        if (prize is null) return null;

        if (!round.WinningIndices.Contains(prize.Index))
        {
            Stage(session, null);
            return null;
        }

        await items.GrantByMailAsync(session.AccountId, session.CharacterId, [new(prize.ItemId, prize.Count)],
            "娃娃机奖励", ct, new(MailDeliveryKey: $"crane:{round.Id:N}") { NotifyOnline = true }).ConfigureAwait(false);
        Stage(session, null);
        return new(prize.ItemId, prize.Count);
    }

    private bool AtCrane(SelectedSessionIdentity session) =>
        sessions.IsInWorld(session) && charactersInWorld.StandingOf(session) is { } standing
        && CraneMinigameLocation.Allows(standing.Area);

    private void Stage(SelectedSessionIdentity session, Round? next)
    {
        var transaction = transactions.Current ?? throw new InvalidOperationException("Crane rounds require a transaction.");
        transaction.Enlist(this, () => new Change(this)).Rounds[session] = next;
    }

    internal bool HasRound(SelectedSessionIdentity session) => rounds.ContainsKey(session);

    internal void Abandon(SelectedSessionIdentity session)
    {
        GameplayWriteAssertion.Writing(nameof(Abandon));
        rounds.Remove(session);
    }

    void ITownAreaChangeObserver.Changed(SelectedSessionIdentity session) => Abandon(session);

    private sealed record Round(Guid Id, CranePrize[] Board, HashSet<ushort> WinningIndices, DateTimeOffset ExpiresAt);

    private sealed class Change(CraneMinigameDomainService owner) : ITransactionParticipant
    {
        internal Dictionary<SelectedSessionIdentity, Round?> Rounds { get; } = [];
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
        ValueTask.FromResult<ISessionDepartureAction?>(crane.HasRound(capture.Session) ? new Abandon(crane) : null);

    private sealed class Abandon(CraneMinigameDomainService crane) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken ct)
        {
            crane.Abandon(context.Session);
            return ValueTask.CompletedTask;
        }
    }
}
