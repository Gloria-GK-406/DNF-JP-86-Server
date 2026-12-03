using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Creatures;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using System.Collections.Immutable;

namespace Dfo.Server.Application.World;

internal sealed partial class DungeonRunStore
{
    internal sealed partial class EntryService
    {
        public DungeonLayout WithGiantDragonCards(IReadOnlyList<DungeonRunParticipant> participants, DungeonLayout layout)
        {
            var cards = CaptureGiantDragonCards(participants.Select(member => member.CharacterId));
            if (cards.IsEmpty) return layout;
            return layout with
            {
                GiantDragonCardsAtEntry = cards.ToImmutableDictionary(card => card.Key, card =>
                    new GiantDragonEntryCard(card.Value, layout.Mode is DungeonRunMode.GiantDragon
                        && store.giantDragons.IsCardActive(layout.DungeonId, card.Value))),
            };
        }

        public ImmutableDictionary<CharacterId, int> StageGiantDragonCardExpiry(IReadOnlyList<CharacterId> participants)
        {
            GameplayWriteAssertion.Writing(nameof(EntryService) + "." + nameof(StageGiantDragonCardExpiry));
            var cards = CaptureGiantDragonCards(participants);
            if (!cards.IsEmpty)
            {
                var transaction = transactions.Current ?? throw new InvalidOperationException("Card consumption requires an entry transaction.");
                transaction.Enlist(new object(), () => new DragonCardExpiry(this, cards));
            }
            return cards;
        }

        private ImmutableDictionary<CharacterId, int> CaptureGiantDragonCards(IEnumerable<CharacterId> participants)
        {
            lock (store.gate)
                return store.pendingGiantDragonCards.Count == 0
                    ? ImmutableDictionary<CharacterId, int>.Empty
                    : participants.Where(store.pendingGiantDragonCards.ContainsKey)
                        .ToImmutableDictionary(character => character, character => store.pendingGiantDragonCards[character]);
        }

        private void ConsumeGiantDragonCards(IEnumerable<CharacterId> characters)
        {
            foreach (var character in characters)
                store.pendingGiantDragonCards.Remove(character);
        }

        private bool CardChanged(CharacterId character, int cardId) =>
            store.pendingGiantDragonCards.GetValueOrDefault(character) != cardId;

        private sealed class DragonCardExpiry(EntryService owner, ImmutableDictionary<CharacterId, int> cards) : ITransactionParticipant
        {
            public bool CommitCanFail => false;
            public ValueTask PrepareAsync(CancellationToken token)
            {
                lock (owner.store.gate)
                    if (cards.Any(card => owner.CardChanged(card.Key, card.Value)))
                        throw new InvalidOperationException("Giant dragon cards changed before entry.");
                return ValueTask.CompletedTask;
            }

            public ValueTask CommitAsync(CancellationToken token)
            {
                lock (owner.store.gate) owner.ConsumeGiantDragonCards(cards.Keys);
                return ValueTask.CompletedTask;
            }

            public ValueTask RollbackAsync(CancellationToken token) => ValueTask.CompletedTask;
        }

        public DungeonEntryChange PreparePartyEntry(
            IReadOnlyList<DungeonRunParticipant> participants,
            DungeonLayout layout,
            DungeonDifficulty difficulty,
            DungeonCellSeed initialCell,
            DungeonRunId runId,
            DateTimeOffset startedAt)
        {
            GameplayWriteAssertion.Writing(nameof(EntryService) + "." + nameof(PreparePartyEntry));
            ArgumentNullException.ThrowIfNull(participants);
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(initialCell);
            if (!initialCell.IsComplete)
                throw new ArgumentException("A dungeon run cannot publish an incomplete Cell.", nameof(initialCell));
            if (initialCell.Cell != layout.StartCell
                || initialCell.MapId != layout.StartRoomMapId)
            {
                throw new ArgumentException(
                    "The initial Cell identity must match the layout's start room.", nameof(initialCell));
            }
            if (participants.Count == 0)
                throw new ArgumentException("A dungeon run requires at least one participant.", nameof(participants));
            if (participants.Any(participant => participant is null))
                throw new ArgumentException("A dungeon participant cannot be null.", nameof(participants));
            if (participants.Select(participant => participant.CharacterId).Distinct().Count()
                != participants.Count)
            {
                throw new ArgumentException(
                    "A character can occur only once in a dungeon run.", nameof(participants));
            }
            if (participants.Select(participant => participant.Slot).Distinct().Count()
                != participants.Count)
            {
                throw new ArgumentException(
                    "A dungeon participant slot can occur only once.", nameof(participants));
            }
            if (participants.Count(participant => participant.IsLeader) != 1)
            {
                throw new ArgumentException(
                    "A dungeon run requires exactly one leader.", nameof(participants));
            }

            var frozen = participants.ToImmutableArray();
            var entryLeader = frozen.Single(participant => participant.IsLeader);
            var partyKey = this.parties.FindParty(new PartyCharacterSnapshot(
                entryLeader.AccountId, entryLeader.CharacterId, 0, null)).Key;
            var currentParty = this.parties.FindByKey(partyKey)
                ?? throw new InvalidOperationException("The entry party no longer exists.");
            if (!currentParty.Members.Select(member => member.CharacterId)
                    .ToHashSet().SetEquals(frozen.Select(participant => participant.CharacterId)))
                throw new InvalidOperationException("The entry roster no longer matches the party.");
            if (!this.participation.TryClaim(
                frozen.Select(x => x.CharacterId).ToArray(), new(DungeonParticipationMode.Ordinary, runId.Value)))
                throw new InvalidOperationException("A dungeon participant is already occupied.");
            if (layout.Mode is DungeonRunMode.Tournament)
                layout = WithGiantDragonCards(frozen, layout);
            var aggregate = new DungeonRunAggregate(
                runId, partyKey, this.parties, frozen, layout, difficulty, startedAt, initialCell, this.materialization.Rule);

            lock (this.store.gate)
            {
                if (this.transactions.Current is { } transaction)
                {
                    var previous = this.store.runsByParty.GetValueOrDefault(partyKey);
                    transaction.Enlist(new object(), () => new EntryCommit(this, aggregate, previous));
                    return aggregate.EntryChange(DungeonEntryChangeKind.Prepared, aggregate.Leader.CharacterId);
                }
                // The party's earlier run ends here without a departure: nobody left, they started over.
                if (this.store.runsByParty.GetValueOrDefault(partyKey) is { } replaced)
                    _ = this.store.EndRun(replaced);

                this.store.Publish(aggregate);
                ConsumeGiantDragonCards(layout.GiantDragonCardsAtEntry.Keys);
                foreach (var participant in frozen)
                    this.weakness.For(participant.CharacterId).PauseRecovery();

                return aggregate.EntryChange(
                    DungeonEntryChangeKind.Prepared,
                    aggregate.Leader.CharacterId);
            }
        }

        public DungeonEntryChange? TryMarkParticipantReady(
            CharacterId characterId,
            DungeonRunId expectedRunId,
            long expectedRoomVersion)
        {
            GameplayWriteAssertion.Writing(nameof(EntryService) + "." + nameof(TryMarkParticipantReady));
            lock (this.store.gate)
            {
                if (this.store.RunOf(characterId) is not { } aggregate
                    || aggregate.RunId != expectedRunId
                    || aggregate.RoomVersion != expectedRoomVersion
                    || !aggregate.ReadyParticipants.Add(characterId))
                {
                    return null;
                }

                if (aggregate.Layout.Mode is DungeonRunMode.LostLand { Plan: var exploration } && aggregate.LostLandExploration is null)
                    aggregate.LostLandExploration = new(this.clock.GetUtcNow().AddSeconds(exploration.FirstLimitSeconds));
                if (aggregate.Layout.Mode is DungeonRunMode.MoroLaboratory laboratory && aggregate.ModeState is null
                    && aggregate.Cells[aggregate.CurrentCell].MapId == laboratory.DefenseMapId)
                {
                    aggregate.ModeState = new DungeonRunModeState.MoroLaboratory(this.clock.GetUtcNow().AddSeconds(laboratory.DefenseSeconds));
                    this.deadlines.Wake(DungeonDeadlineKind.MoroLaboratory);
                }
                if (aggregate.Layout.Mode.Kind == DungeonRunKind.HalloweenTrain && aggregate.ModeState is null)
                    aggregate.ModeState = new DungeonRunModeState.HalloweenTrain(this.clock.GetUtcNow());
                if (aggregate.Layout.Mode is DungeonRunMode.YundyRun && aggregate.ModeState is null)
                    aggregate.ModeState = new DungeonRunModeState.YundyRun(this.clock.GetUtcNow());
                aggregate.EntryRevision++;
                // Starts the limit, or lets a completion that was waiting for a ready participant come due.
                if (aggregate.Layout.Mode is DungeonRunMode.LostLand) this.deadlines.Wake(DungeonDeadlineKind.LostLandCompletion);
                if (aggregate.Participants.All(member => aggregate.ReadyParticipants.Contains(member.CharacterId)))
                {
                    var cell = aggregate.Cells[aggregate.CurrentCell];
                    cell.Mechanisms = cell.Mechanisms.Select(state => this.mechanismRules.Start(state, this.clock.GetUtcNow())).ToArray();
                    if (cell.IsCleared)
                        cell.Mechanisms = cell.Mechanisms.Select(state => this.mechanismRules.Complete(state, this.clock.GetUtcNow())).ToArray();
                    this.deadlines.Wake(DungeonDeadlineKind.RoomMechanism);
                }
                return aggregate.EntryChange(DungeonEntryChangeKind.ParticipantReady, characterId);
            }
        }

        public DungeonEntryChange? FindEntryChange(CharacterId characterId)
        {
            lock (this.store.gate)
            {
                return this.store.RunOf(characterId) is { } aggregate
                    ? aggregate.EntryChange(DungeonEntryChangeKind.Snapshot, characterId)
                    : null;
            }
        }

        public bool TryAbortEntry(
            DungeonRunId expectedRunId,
            long expectedEntryRevision,
            IReadOnlyList<CharacterId> expectedRecipients)
        {
            GameplayWriteAssertion.Writing(nameof(EntryService) + "." + nameof(TryAbortEntry));
            ArgumentNullException.ThrowIfNull(expectedRecipients);
            lock (this.store.gate)
            {
                if (!this.store.runsById.TryGetValue(expectedRunId, out var aggregate)
                    || aggregate.EntryRevision != expectedEntryRevision
                    || !aggregate.Participants.Select(participant => participant.CharacterId)
                        .ToHashSet().SetEquals(expectedRecipients))
                {
                    return false;
                }

                foreach (var (character, card) in aggregate.Layout.GiantDragonCardsAtEntry)
                    store.pendingGiantDragonCards.TryAdd(character, card.Id);
                _ = this.store.EndRun(aggregate);
                return true;
            }
        }
        public DungeonRunState? TryMove(CharacterId characterId, MazeCell target)
        {
            GameplayWriteAssertion.Writing(nameof(EntryService) + "." + nameof(TryMove));
            lock (this.store.gate)
            {
                return this.TryMoveCore(characterId, expectedRunId: null, expectedRoomVersion: null, target);
            }
        }

        public DungeonRunState? TryMove(
            CharacterId characterId,
            DungeonRunId expectedRunId,
            long expectedRoomVersion,
            MazeCell target)
        {
            GameplayWriteAssertion.Writing(nameof(EntryService) + "." + nameof(TryMove));
            lock (this.store.gate)
            {
                return this.TryMoveCore(
                    characterId, expectedRunId, expectedRoomVersion, target, preparedCell: null);
            }
        }

        public DungeonRunState? TryMove(
            CharacterId characterId,
            DungeonRunId expectedRunId,
            long expectedRoomVersion,
            MazeCell target,
            DungeonCellSeed? preparedCell)
        {
            GameplayWriteAssertion.Writing(nameof(EntryService) + "." + nameof(TryMove));
            lock (this.store.gate)
            {
                return this.TryMoveCore(
                    characterId, expectedRunId, expectedRoomVersion, target, preparedCell);
            }
        }

        private DungeonRunState? TryMoveCore(
            CharacterId characterId,
            DungeonRunId? expectedRunId,
            long? expectedRoomVersion,
            MazeCell target,
            DungeonCellSeed? preparedCell = null, bool lostLandItem = false, bool seaChaseResult = false)
        {
            DungeonRunState? Refused(string reason, DungeonRunAggregate? run)
            {
                if (logger.IsEnabled(LogLevel.Debug))
                    logger.LogDebug("Dungeon move aggregate refused character={CharacterId} run={RunId} expectedRun={ExpectedRunId} version={RoomVersion} expectedVersion={ExpectedVersion} from={FromCell} target={TargetCell} reason={Reason}",
                        characterId, run?.RunId, expectedRunId, run?.RoomVersion, expectedRoomVersion, run?.CurrentCell, target, reason);
                return null;
            }

            if (this.store.RunOf(characterId) is not { } aggregate)
                return Refused("NoRun", null);
            if (aggregate.Layout.Mode is DungeonRunMode.YundyRun)
                return Refused("YundyRunSingleTrack", aggregate);
            if (aggregate.LostLandExploration?.HasExpired(this.clock.GetUtcNow()) == true)
                return Refused("LostLandEnded", aggregate);
            if (aggregate.Layout.Mode is DungeonRunMode.MoroLaboratory laboratory
                && (aggregate.Cells[aggregate.CurrentCell].MapId == laboratory.DefenseMapId
                    || !aggregate.Cells[aggregate.CurrentCell].IsCleared))
                return Refused("LaboratoryRoomLocked", aggregate);
            if (!this.IsCurrentLeader(aggregate, characterId))
                return Refused("NotLeader", aggregate);
            if (expectedRunId is { } runId && aggregate.RunId != runId)
                return Refused("RunChanged", aggregate);
            if (expectedRoomVersion is { } version && aggregate.RoomVersion != version)
                return Refused("RoomVersionChanged", aggregate);
            if (aggregate.Claims.Deaths.Keys.Any(actor => actor.Cell == aggregate.CurrentCell))
                return Refused("ActorDeathPending", aggregate);
            if (aggregate.Claims.GroundDrops.Keys.Any(key => key.Drop.Cell == aggregate.CurrentCell))
                return Refused("GroundDropPending", aggregate);
            if (aggregate.Claims.PreparedGroundDrops.Any(key => key.Drop.Cell == aggregate.CurrentCell))
                return Refused("GroundDropPrepared", aggregate);
            // 70 move_map @ 0x085A8FF5 refuses every move once the clear conditions are met: the
            // run ends where its clear opened.
            if (aggregate.Layout.ClearsOnConditions && aggregate.ClearedAt is not null)
                return Refused("ClearConditionsMet", aggregate);
            DungeonRunModeState.HerasTrial? nextTrapState = null;
            var trialRun = aggregate.Layout.Mode as DungeonRunMode.HerasTrial;
            if (trialRun is not null)
            {
                if (trialRun.Plan.ResolveMove(aggregate.ViewFor(characterId), target) is not { } trialDestination)
                    return Refused("HerasTrialGate", aggregate);
                target = trialDestination;
                if (aggregate.ModeState is DungeonRunModeState.HerasTrial { Pending: { } pending } state)
                    nextTrapState = state with
                    {
                        Pending = null,
                        UsedGates = state.UsedGates.Add(aggregate.CurrentCell),
                        ExperienceBonusPercent = pending.Gate.ExperienceBonusPercent,
                        BuffExpiresAt = clock.GetUtcNow() + trialRun.Plan.BuffDuration,
                    };
            }
            if (!GothicPartyRuleService.AllowsNextRoom(aggregate.Layout, aggregate.CurrentCell, target,
                    aggregate.Cells[aggregate.CurrentCell].IsCleared))
                return Refused("GothicPartyNextRoomNotReady", aggregate);
            DungeonRunModeState.SeaChase? chaseOutcome = null;
            var reviveOnLanding = false;
            if (aggregate.Layout.IsSeaChaseOpening(aggregate.CurrentCell)
                && aggregate.Layout.Mode is DungeonRunMode.SeaChase(var chase))
            {
                var succeeded = target == chase.SuccessCell;
                if (aggregate.ModeState is not null || !aggregate.ReadyParticipants.Contains(characterId)
                    || (succeeded ? !seaChaseResult : target != chase.FailureCell))
                    return Refused("SeaChaseOpening", aggregate);
                chaseOutcome = new(succeeded);
                reviveOnLanding = chase.ReviveOnLanding;
            }
            else if (seaChaseResult)
                return Refused("OutsideSeaChaseOpening", aggregate);

            var warp = aggregate.Layout.IsWarp(aggregate.CurrentCell, target);
            if (warp && !aggregate.Cells[aggregate.CurrentCell].IsCleared)
                return Refused("WarpRoomNotCleared", aggregate);
            if (trialRun is null && chaseOutcome is null && !warp && aggregate.Layout.Mode is not DungeonRunMode.LostLand && Math.Abs(target.X - aggregate.CurrentCell.X)
                    + Math.Abs(target.Y - aggregate.CurrentCell.Y) != 1)
                return Refused("NotAdjacent", aggregate);
            if (lostLandItem && (aggregate.Layout.Mode is not DungeonRunMode.LostLand || !aggregate.Layout.Cells.TryGetValue(target, out var destination)
                || destination.MapCandidates.Count == 0)) return Refused("InvalidLostLandDestination", aggregate);
            if (!lostLandItem && trialRun is null && !aggregate.Layout.CanTraverse(aggregate.CurrentCell, target))
                return Refused("Disconnected", aggregate);
            if (!this.sealedTreasureRules.AllowsTraversal(aggregate.Layout.DungeonId,
                    aggregate.KilledMonsterCodes, aggregate.CurrentCell, target))
                return Refused("SealedTreasureGate", aggregate);
            if (!RoundTableDungeonRuleService.AllowsTraversal(aggregate.Layout, aggregate.KilledMonsterCodes, target))
                return Refused("CamlannGatekeepersAlive", aggregate);
            if (!ThreeKingdomsDungeonRuleService.AllowsTraversal(aggregate.Layout, aggregate.KilledMonsterCodes, target))
                return Refused("ThreeKingdomsBossGate", aggregate);
            if (aggregate.Cells[aggregate.CurrentCell].MechanismBlocksClear)
                return Refused("MechanismBlocksClear", aggregate);
            if (aggregate.Cells[aggregate.CurrentCell].Mechanisms.Any(state =>
                    !this.mechanismRules.AllowsExit(state, aggregate.CurrentCell, target)))
                return Refused("MechanismBlocksExit", aggregate);
            if (preparedCell is not null
                    && (preparedCell.Cell != target || preparedCell.MapId <= 0
                        || (aggregate.Cells.TryGetValue(target, out var retained) && retained.MapId != preparedCell.MapId)))
                return Refused("PreparedCellMismatch", aggregate);
            if (!aggregate.Cells.ContainsKey(target) && (preparedCell is null || !preparedCell.IsComplete))
                return Refused("IncompleteCell", aggregate);
            var nextModeState = (DungeonRunModeState?)nextTrapState ?? chaseOutcome;
            if (this.transactions.Current is { } transaction)
            {
                var cell = aggregate.Cells.GetValueOrDefault(target) ?? aggregate.CreateCell(preparedCell!);
                var movement = transaction.Enlist(new object(), () => new MoveCommit(this, aggregate, characterId,
                    target, cell, nextModeState, reviveOnLanding));
                return movement.Preview;
            }
            if (!aggregate.Cells.ContainsKey(target))
            {
                if (preparedCell is null || !preparedCell.IsComplete)
                    return null;
                aggregate.Cells.Add(
                    target,
                    aggregate.CreateCell(preparedCell));
            }
            CommitMovement(aggregate, target, nextModeState, reviveOnLanding);
            return aggregate.ViewFor(characterId);
        }

        private void CommitMovement(DungeonRunAggregate run, MazeCell target,
            DungeonRunModeState? nextModeState, bool reviveOnLanding)
        {
            run.CurrentCell = target;
            run.VisitedCells = run.VisitedCells.Add(target);
            run.RoomVersion++;
            run.EntryRevision++;
            run.ReadyParticipants.Clear();
            if (nextModeState is not null) run.ModeState = nextModeState;
            if (reviveOnLanding && run.DeadParticipants.Count != 0)
            {
                run.DeadParticipants.Clear();
                run.Claims.WipeDeadline = null;
                run.RuntimeRevision++;
            }
            deadlines.Wake(DungeonDeadlineKind.RoomMechanism);
        }

        private bool IsCurrentLeader(DungeonRunAggregate aggregate, CharacterId characterId)
        {
            return aggregate.Participants.Any(participant =>
                participant.CharacterId == characterId && participant.IsLeader);
        }
        /// <summary>Publishes a prepared run, ending the party's earlier run without a departure.</summary>
        private sealed class EntryCommit(EntryService owner, DungeonRunAggregate next,
            DungeonRunAggregate? previous) : ITransactionParticipant
        {
            public bool CommitCanFail => false;
            public ValueTask PrepareAsync(CancellationToken token)
            {
                lock (owner.store.gate)
                    if (owner.store.runsByParty.GetValueOrDefault(next.PartyKey) != previous
                        || next.Layout.GiantDragonCardsAtEntry.Any(card => owner.CardChanged(card.Key, card.Value.Id)))
                        throw new InvalidOperationException("Dungeon entry changed before commit.");
                return ValueTask.CompletedTask;
            }
            public ValueTask CommitAsync(CancellationToken token)
            {
                lock (owner.store.gate)
                {
                    if (previous is not null)
                        _ = owner.store.EndRun(previous);
                    owner.store.Publish(next);
                    owner.ConsumeGiantDragonCards(next.Layout.GiantDragonCardsAtEntry.Keys);
                    foreach (var id in next.EntrantIds)
                    {
                        owner.weakness.For(id).PauseRecovery();
                        owner.creatures.ChangeCombat(id, true);
                    }
                }
                return ValueTask.CompletedTask;
            }
            public ValueTask RollbackAsync(CancellationToken token) => ValueTask.CompletedTask;
        }
        private sealed class MoveCommit : ITransactionParticipant
        {
            private readonly EntryService owner;
            private readonly DungeonRunAggregate run;
            private readonly MazeCell target;
            private readonly DungeonCellAggregate cell;
            private readonly long version;
            private readonly CharacterId leader;
            private readonly CharacterId[] members;
            private readonly DungeonRunModeState? expectedModeState;
            private readonly DungeonRunModeState? nextModeState;
            private readonly bool reviveOnLanding;
            public DungeonRunState Preview { get; }
            public bool CommitCanFail => false;
            public MoveCommit(EntryService owner, DungeonRunAggregate run, CharacterId leader,
                MazeCell target, DungeonCellAggregate cell, DungeonRunModeState? nextModeState,
                bool reviveOnLanding)
            {
                this.owner = owner; this.run = run; this.target = target; this.cell = cell;
                this.version = run.RoomVersion; this.leader = leader;
                expectedModeState = run.ModeState;
                this.nextModeState = nextModeState;
                this.reviveOnLanding = reviveOnLanding;
                var current = run.ViewFor(leader);
                members = current.Participants.Select(x => x.CharacterId).ToArray();
                Preview = current with {
                    CurrentCell = target, CurrentRoomMapId = cell.MapId,
                    VisitedCells = run.VisitedCells.Add(target), RoomVersion = version + 1,
                    EntryRevision = run.EntryRevision + 1, ReadyParticipants = ImmutableHashSet<CharacterId>.Empty,
                    CurrentCellState = cell.Snapshot(), ClearOpen = cell.ClearOpen,
                    ModeState = nextModeState ?? current.ModeState,
                    DeadParticipants = reviveOnLanding ? [] : current.DeadParticipants,
                    RuntimeRevision = reviveOnLanding && current.DeadParticipants.Count != 0
                        ? current.RuntimeRevision + 1 : current.RuntimeRevision
                };
            }
            public ValueTask PrepareAsync(CancellationToken token)
            {
                lock (owner.store.gate)
                    if (owner.store.RunOf(leader) != run || run.RoomVersion != version
                        || (nextModeState is not null && run.ModeState != expectedModeState)
                        || !owner.IsCurrentLeader(run, leader)
                        || !run.ViewFor(leader).Participants.Select(x => x.CharacterId).ToHashSet().SetEquals(members))
                        throw new InvalidOperationException("Dungeon room changed before commit.");
                return ValueTask.CompletedTask;
            }
            public ValueTask CommitAsync(CancellationToken token)
            {
                lock (owner.store.gate)
                {
                    run.Cells.TryAdd(target, cell);
                    owner.CommitMovement(run, target, nextModeState, reviveOnLanding);
                }
                return ValueTask.CompletedTask;
            }
            public ValueTask RollbackAsync(CancellationToken token) => ValueTask.CompletedTask;
        }
        public DungeonRunState? TryMoveByLostLandItem(Dfo.Server.Data.Characters.CharacterId character,
            DungeonRunId id, long version, Dfo.Server.Abstractions.Content.MazeCell target, DungeonCellSeed? preparedCell)
        {
            GameplayWriteAssertion.Writing(nameof(EntryService) + "." + nameof(TryMoveByLostLandItem));
            return TryMoveCore(character, id, version, target, preparedCell, lostLandItem: true);
        }

        public DungeonRunState? TryMoveBySeaChaseResult(CharacterId character,
            DungeonRunId id, long version, MazeCell target, DungeonCellSeed? preparedCell)
        {
            GameplayWriteAssertion.Writing(nameof(EntryService) + "." + nameof(TryMoveBySeaChaseResult));
            lock (store.gate)
                return TryMoveCore(character, id, version, target, preparedCell, seaChaseResult: true);
        }
    }
}
