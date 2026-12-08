using System.Collections.Immutable;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed partial class DungeonRunStore
{
    internal sealed class YundyRunService(DungeonRunStore store, IDomainTransactionAccessor transactions,
        YundyRunRuleService ruleService)
    {
        public (DungeonRunId RunId, DungeonRunModeState.YundyRun Expected, YundyRunReward? Reward)? PrepareReport(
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

                switch (ruleService.EvaluateReport(rules, report, state.ReportedPickups, state.StartedAt, now))
                {
                    case YundyRunReportDecision.Progress progress:
                        Stage(run, state, state with { ReportedPickups = progress.ReportedPickups });
                        return null;
                    case YundyRunReportDecision.Settlement settlement:
                        return (run.RunId, state, settlement.Reward);
                    default:
                        return null;
                }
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
