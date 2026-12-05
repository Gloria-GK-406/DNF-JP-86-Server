using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.World;

internal sealed partial class DungeonRunStore
{
    internal bool StageHalloweenTrainResult(IDomainTransaction transaction, CharacterId character, DungeonRunId runId,
        DungeonRunModeState.HalloweenTrain expected, HalloweenTrainResult result, DateTimeOffset returnAt)
    {
        GameplayWriteAssertion.Writing(nameof(StageHalloweenTrainResult));
        lock (gate)
        {
            if (RunOf(character) is not { } run || run.RunId != runId || run.ModeState != expected
                || expected.Result is not null || run.DeadParticipants.Contains(character))
                return false;
            transaction.Enlist((run, "halloween-train-result"),
                () => new HalloweenTrainSettlement(this, run, expected, result, returnAt));
            return true;
        }
    }

    private sealed class HalloweenTrainSettlement(DungeonRunStore owner, DungeonRunAggregate run,
        DungeonRunModeState.HalloweenTrain expected, HalloweenTrainResult result, DateTimeOffset returnAt) : ITransactionParticipant
    {
        public bool CommitCanFail => false;

        public ValueTask PrepareAsync(CancellationToken ct)
        {
            lock (owner.gate)
                if (owner.runsById.GetValueOrDefault(run.RunId) != run || run.ModeState != expected)
                    throw new InvalidOperationException("Halloween train result reservation is stale.");
            return ValueTask.CompletedTask;
        }

        public ValueTask CommitAsync(CancellationToken ct)
        {
            lock (owner.gate)
            {
                run.ModeState = expected with { Result = result };
                run.Claims.ClearReturnDeadline = returnAt;
                run.RuntimeRevision++;
            }
            return ValueTask.CompletedTask;
        }

        public ValueTask RollbackAsync(CancellationToken ct) => ValueTask.CompletedTask;
    }
}
