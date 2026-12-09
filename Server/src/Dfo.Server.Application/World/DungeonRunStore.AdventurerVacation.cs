using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed partial class DungeonRunStore
{
    internal sealed class AdventurerVacationService(DungeonRunStore store, IDomainTransactionAccessor transactions)
    {
        internal bool TryStageReport(SelectedSessionIdentity session, DungeonRunId id,
            DungeonRunModeState.AdventurerVacation expected, DungeonRunModeState.AdventurerVacation next)
        {
            GameplayWriteAssertion.Writing(nameof(AdventurerVacationService) + "." + nameof(TryStageReport));
            lock (store.gate)
            {
                if (expected.Settled || store.RunOf(session.CharacterId) is not { } run || run.RunId != id
                    || run.Layout.Mode is not DungeonRunMode.AdventurerVacation || run.ModeState != expected
                    || run.Leader.AccountId != session.AccountId || !run.ReadyParticipants.Contains(session.CharacterId))
                    return false;
                var transaction = transactions.Current
                    ?? throw new InvalidOperationException("A vacation report needs a gameplay transaction.");
                transaction.Enlist((this, id), () => new ReportParticipant(store, run, expected, next));
                return true;
            }
        }

        private sealed class ReportParticipant(DungeonRunStore store, DungeonRunAggregate run,
            DungeonRunModeState.AdventurerVacation expected, DungeonRunModeState.AdventurerVacation next)
            : ITransactionParticipant
        {
            public bool CommitCanFail => false;

            public ValueTask PrepareAsync(CancellationToken ct)
            {
                lock (store.gate)
                    if (store.runsById.GetValueOrDefault(run.RunId) != run || run.ModeState != expected)
                        throw new InvalidOperationException("The vacation report no longer belongs to the active run.");
                return ValueTask.CompletedTask;
            }

            public ValueTask CommitAsync(CancellationToken ct)
            {
                lock (store.gate)
                {
                    run.ModeState = next;
                    run.RuntimeRevision++;
                }
                return ValueTask.CompletedTask;
            }

            public ValueTask RollbackAsync(CancellationToken ct) => ValueTask.CompletedTask;
        }
    }
}
