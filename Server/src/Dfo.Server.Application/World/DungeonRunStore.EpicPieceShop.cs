using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed partial class DungeonRunStore
{
    internal sealed class EpicPieceShopService(DungeonRunStore store, IDomainTransactionAccessor transactions)
        : IEpicPieceShopRunDomainService
    {
        public EpicPieceShopVisit? FindShop(SelectedSessionIdentity session)
        {
            lock (store.gate)
            {
                var run = Current(session);
                return run is null ? null : new(run.RunId, run.RoomVersion, run.ProgressFor(session.CharacterId).EpicPieceOffer);
            }
        }

        public bool TryStageOffer(SelectedSessionIdentity session, EpicPieceShopVisit visit, EpicPieceShopOffer offer)
        {
            GameplayWriteAssertion.Writing(nameof(EpicPieceShopService) + "." + nameof(TryStageOffer));
            var transaction = transactions.Current ?? throw new InvalidOperationException("Epic piece offers require a transaction.");
            lock (store.gate)
            {
                if (Current(session) is not { } run || !Matches(run, session, visit)) return false;

                var change = new OfferCommit(store, this, run, session, visit, offer);
                return ReferenceEquals(change, transaction.Enlist((this, run.RunId, session.CharacterId), () => change));
            }
        }

        private DungeonRunAggregate? Current(SelectedSessionIdentity session) =>
            store.RunOf(session.CharacterId) is { HasEpicPieceShop: true } run
            && run.ReadyParticipants.Contains(session.CharacterId)
            && run.Participants.Any(member => member.CharacterId == session.CharacterId && member.AccountId == session.AccountId)
            && !run.DeadParticipants.Contains(session.CharacterId)
                ? run : null;

        private static bool Matches(DungeonRunAggregate run, SelectedSessionIdentity session, EpicPieceShopVisit visit) =>
            run.RunId == visit.RunId && run.RoomVersion == visit.RoomVersion
            && ReferenceEquals(run.ProgressFor(session.CharacterId).EpicPieceOffer, visit.Offer);

        private sealed class OfferCommit(DungeonRunStore store, EpicPieceShopService owner, DungeonRunAggregate run, SelectedSessionIdentity session,
            EpicPieceShopVisit visit, EpicPieceShopOffer offer) : ITransactionParticipant
        {
            public bool CommitCanFail => false;

            public ValueTask PrepareAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                lock (store.gate)
                {
                    if (owner.Current(session) != run || !Matches(run, session, visit))
                        throw new InvalidOperationException("Epic piece offer changed before the transaction prepared.");
                }
                return ValueTask.CompletedTask;
            }

            public ValueTask CommitAsync(CancellationToken cancellationToken)
            {
                lock (store.gate)
                    run.ProgressFor(session.CharacterId).EpicPieceOffer = offer;
                return ValueTask.CompletedTask;
            }

            public ValueTask RollbackAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
        }
    }
}
