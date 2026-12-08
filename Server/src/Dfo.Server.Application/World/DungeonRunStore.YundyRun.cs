using System.Collections.Immutable;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed partial class DungeonRunStore
{
    internal sealed class YundyRunService(DungeonRunStore store, IDomainTransactionAccessor transactions)
    {
        // The client's finish animation and network delivery follow the gameplay timer.
        private static readonly TimeSpan ReportGrace = TimeSpan.FromSeconds(15);
        private static readonly TimeSpan MinimumFinishTime = TimeSpan.FromSeconds(5);

        public (DungeonRunId RunId, DungeonRunModeState.YundyRun Expected, int RewardCount)? PrepareReport(
            SelectedSessionIdentity session, YundyRunReport report, DateTimeOffset now)
        {
            GameplayWriteAssertion.Writing(nameof(YundyRunService) + "." + nameof(PrepareReport));
            lock (store.gate)
            {
                if (store.RunOf(session.CharacterId) is not { } run
                    || run.Layout.Mode is not DungeonRunMode.YundyRun { Rules: var rules }
                    || run.ModeState is not DungeonRunModeState.YundyRun { Settled: false } state
                    || !run.ReadyParticipants.Contains(session.CharacterId)
                    || run.Leader.AccountId != session.AccountId)
                    return null;

                var elapsed = now - state.StartedAt;
                var deadline = TimeSpan.FromSeconds(rules.LimitSeconds) + ReportGrace;
                if (report.Kind == YundyRunReportKind.Progress)
                {
                    if (elapsed <= deadline && report.Pending is > 0 and <= 40 && report.Total == 0 && report.Bonus == 0)
                    {
                        var reported = Math.Min(rules.MaxPickups, state.ReportedPickups + (int)report.Pending);
                        Stage(run, state, state with { ReportedPickups = reported });
                    }
                    return null;
                }

                if (report.Kind != YundyRunReportKind.Result || report.Bonus is not (0 or 50)
                    || report.Total < report.Bonus || report.Pending > rules.MaxPickups
                    || report.Bonus != 0 && elapsed < MinimumFinishTime)
                    return null;

                var withinWindow = elapsed <= deadline;
                var finished = withinWindow && report.Bonus == 50;
                var corroborated = state.ReportedPickups + (int)report.Pending;
                var collected = withinWindow
                    ? (int)Math.Min(report.Total - report.Bonus, Math.Min(rules.MaxPickups, corroborated))
                    : 0;
                var awarded = rules.GrantRewards ? collected + (finished ? rules.FinishBonus : 0) : 0;
                return (run.RunId, state, awarded);
            }
        }

        public void StageSettlement(DungeonRunId runId, DungeonRunModeState.YundyRun expected, ImmutableArray<BusinessSlot> rewardSlots)
        {
            lock (store.gate)
            {
                if (!store.runsById.TryGetValue(runId, out var run) || run.ModeState != expected)
                    throw new InvalidOperationException("The YundyRun report no longer belongs to the active run.");
                Stage(run, expected, expected with { Settled = true, RewardSlots = rewardSlots });
            }
        }

        private void Stage(DungeonRunAggregate run, DungeonRunModeState.YundyRun expected, DungeonRunModeState.YundyRun next)
        {
            var transaction = transactions.Current ?? throw new InvalidOperationException("A YundyRun report needs a gameplay transaction.");
            transaction.Enlist((this, run.RunId), () => new ReportParticipant(store, run, expected, next));
        }

        private sealed class ReportParticipant(DungeonRunStore store, DungeonRunAggregate run,
            DungeonRunModeState.YundyRun expected, DungeonRunModeState.YundyRun next) : ITransactionParticipant
        {
            public bool CommitCanFail => false;

            public ValueTask PrepareAsync(CancellationToken ct)
            {
                lock (store.gate)
                {
                    if (store.runsById.GetValueOrDefault(run.RunId) != run || run.ModeState != expected)
                        throw new InvalidOperationException("The YundyRun report no longer belongs to the active run.");
                }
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
