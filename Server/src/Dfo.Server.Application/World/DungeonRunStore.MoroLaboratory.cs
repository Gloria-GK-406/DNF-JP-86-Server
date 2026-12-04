using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed partial class DungeonRunStore
{
    internal sealed partial class TimerService
    {
        public IReadOnlyList<MoroLaboratoryDefenseDeadline> PendingMoroLaboratoryDefenses()
        {
            lock (store.gate)
                return store.runsById.Values
                    .Where(run => run.ModeState is DungeonRunModeState.MoroLaboratory { Won: null })
                    .Select(run => Deadline(run, (DungeonRunModeState.MoroLaboratory)run.ModeState!)).ToArray();
        }

        public bool? StageMoroLaboratoryDefense(MoroLaboratoryDefenseDeadline deadline, DateTimeOffset now)
        {
            GameplayWriteAssertion.Writing(nameof(StageMoroLaboratoryDefense));
            var transaction = transactions.Current is { IsReadOnly: false } active
                ? active : throw new InvalidOperationException("Laboratory settlement requires a writable transaction.");
            lock (store.gate)
            {
                if (!store.runsById.TryGetValue(deadline.RunId, out var run)
                    || run.Layout.Mode is not DungeonRunMode.MoroLaboratory laboratory
                    || run.ModeState is not DungeonRunModeState.MoroLaboratory { Won: null } defense
                    || Deadline(run, defense) != deadline || now < deadline.At
                    || run.Cells[run.CurrentCell].MapId != laboratory.DefenseMapId || run.Participants.Length == 0)
                    return null;

                var won = defense.TowerDestroyedAt is null && !IsPartyWiped(run);
                transaction.Enlist((this, deadline.RunId), () => new LaboratorySettlement(this, run, deadline, defense, won));
                return won;
            }
        }

        private static MoroLaboratoryDefenseDeadline Deadline(DungeonRunAggregate run, DungeonRunModeState.MoroLaboratory defense) =>
            new(run.RunId, run.RoomVersion, defense.TowerDestroyedAt ?? defense.EndsAt);

        private sealed class LaboratorySettlement(TimerService owner, DungeonRunAggregate run,
            MoroLaboratoryDefenseDeadline deadline, DungeonRunModeState.MoroLaboratory defense, bool won) : ITransactionParticipant
        {
            public bool CommitCanFail => false;

            public ValueTask PrepareAsync(CancellationToken ct)
            {
                lock (owner.store.gate)
                    if (owner.store.runsById.GetValueOrDefault(run.RunId) != run || run.ModeState != defense
                        || run.RoomVersion != deadline.RoomVersion || run.Cells[run.CurrentCell].ClearOpen)
                        throw new InvalidOperationException("Laboratory defense settlement changed before commit.");
                return ValueTask.CompletedTask;
            }

            public ValueTask CommitAsync(CancellationToken ct)
            {
                lock (owner.store.gate)
                {
                    run.ModeState = defense with { Won = won };
                    if (won)
                        owner.store.TryOpenClear(run.Participants[0].CharacterId, run.RunId, run.RoomVersion, defense.EndsAt);
                    else
                        run.RuntimeRevision++;
                }
                return ValueTask.CompletedTask;
            }

            public ValueTask RollbackAsync(CancellationToken ct) => ValueTask.CompletedTask;
        }
    }
}
