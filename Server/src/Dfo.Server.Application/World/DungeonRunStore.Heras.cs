using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.World;

internal sealed partial class DungeonRunStore
{
    internal sealed partial class EntryService
    {
        public HerasTrapResult? StageActivation(CharacterId character, DungeonRunId runId, long roomVersion)
        {
            GameplayWriteAssertion.Writing(nameof(EntryService) + "." + nameof(StageActivation));
            var transaction = transactions.Current ?? throw new InvalidOperationException("Heras trap activation requires a write transaction.");
            lock (store.gate)
            {
                if (store.RunOf(character) is not { } run || run.RunId != runId || run.RoomVersion != roomVersion
                    || !run.ReadyParticipants.Contains(character) || run.DeadParticipants.Contains(character)
                    || run.Layout.Mode is not DungeonRunMode.HerasTrial { Plan: var plan }
                    || !plan.Gates.TryGetValue(run.CurrentCell, out var gate))
                    return null;
                var previous = run.ModeState as DungeonRunModeState.HerasTrial ?? new([]);
                if (previous.UsedGates.Contains(run.CurrentCell))
                    return null;
                if (previous.Pending is { } pending)
                    return pending.RoomVersion == roomVersion ? pending : null;
                var result = new HerasTrapResult(roomVersion, gate, gate.Target == plan.MidBossCell);
                transaction.Enlist((runId, roomVersion, "heras-trap"),
                    () => new HerasTrapCommit(this, character, run, roomVersion, run.ModeState, previous with { Pending = result }));
                return result;
            }
        }

        private sealed class HerasTrapCommit(EntryService owner, CharacterId character, DungeonRunAggregate run,
            long roomVersion, DungeonRunModeState? expected, DungeonRunModeState.HerasTrial next) : ITransactionParticipant
        {
            public bool CommitCanFail => false;

            public ValueTask PrepareAsync(CancellationToken token)
            {
                lock (owner.store.gate)
                    if (owner.store.RunOf(character) != run || run.RoomVersion != roomVersion || run.ModeState != expected)
                        throw new InvalidOperationException("Heras trap changed before commit.");
                return ValueTask.CompletedTask;
            }

            public ValueTask CommitAsync(CancellationToken token)
            {
                lock (owner.store.gate)
                    run.ModeState = next;
                return ValueTask.CompletedTask;
            }

            public ValueTask RollbackAsync(CancellationToken token) => ValueTask.CompletedTask;
        }
    }
}
