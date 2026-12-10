using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed partial class DungeonRunStore
{
    internal sealed partial class SettlementService
    {
        public bool TryStageTreasureCityPurchase(CharacterId characterId, DungeonRunId runId, long roomVersion, int itemId)
        {
            GameplayWriteAssertion.Writing(nameof(TryStageTreasureCityPurchase));
            var transaction = transactions.Current is { IsReadOnly: false } active ? active
                : throw new InvalidOperationException("Treasure City stock requires a writable purchase transaction.");
            lock (store.gate)
            {
                if (store.RunOf(characterId) is not { ModeState: DungeonRunModeState.TreasureCity state } run
                    || run.RunId != runId || run.RoomVersion != roomVersion || state.PurchasedItems.Contains(itemId))
                    return false;
                var change = new TreasureCityStockCommit(store, run, characterId, roomVersion, state, itemId);
                return ReferenceEquals(change, transaction.Enlist((this, runId, "treasure-city-stock"), () => change));
            }
        }

        private sealed class TreasureCityStockCommit(DungeonRunStore store, DungeonRunAggregate run, CharacterId character,
            long roomVersion, DungeonRunModeState.TreasureCity expected, int itemId) : ITransactionParticipant
        {
            public bool CommitCanFail => false;

            public ValueTask PrepareAsync(CancellationToken ct)
            {
                ct.ThrowIfCancellationRequested();
                lock (store.gate)
                    if (store.RunOf(character) != run || run.RoomVersion != roomVersion || !ReferenceEquals(run.ModeState, expected))
                        throw new InvalidOperationException("Treasure City stock changed before purchase prepared.");
                return ValueTask.CompletedTask;
            }

            public ValueTask CommitAsync(CancellationToken ct)
            {
                lock (store.gate)
                    run.ModeState = expected with { PurchasedItems = expected.PurchasedItems.Add(itemId) };
                return ValueTask.CompletedTask;
            }

            public ValueTask RollbackAsync(CancellationToken ct) => ValueTask.CompletedTask;
        }
    }
}
