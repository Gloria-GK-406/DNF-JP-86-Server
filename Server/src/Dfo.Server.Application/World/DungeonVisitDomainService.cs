using System.Collections.Immutable;
using Dfo.Server.Data.World;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Abstractions.World.IllusionTower;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dfo.Server.Application.World;

/// <summary>
/// Entering a dungeon and walking between its rooms.
/// </summary>
/// <remarks>
/// This used to be assembled inside two protocol handlers, which is what `AGENTS.md` forbids under
/// "handler 不得承载业务语义": the order of the three steps is the business, and a handler that
/// carries it is a handler the domain layer knows nothing about.
/// </remarks>
internal sealed class DungeonVisitDomainService(
    IDungeonStructureRuleService layouts,
    IDungeonRunEntryDomainService runs,
    IDungeonSelectionRuleService selection,
    IDungeonCellFactory cells,
    ICharacterFatigueDomainService fatigue, IDungeonAdmissionDomainService admission,
    IIllusionTowerDomainService tower, ILuckyDungeonEntryBenefits luckyCharacters, DungeonFatigueCosts fatigueCosts, TimeProvider clock,
    ILogger<DungeonVisitDomainService> logger, AncientGateEntryDomainService ancientGate,
    ICaptureAntonieDomainService captureAntonie, DungeonPlacementDomainService placements) : IDungeonVisitDomainService
{
    private readonly ILogger<DungeonVisitDomainService> logger = logger;
    public bool DefersSelectionState(byte characterLevel, bool tutorialCompleted = false) =>
        selection.DefersSelectionState(characterLevel, tutorialCompleted);

    public async ValueTask<DungeonEntry?> EnterAsync(
        CharacterId characterId,
        int dungeonId,
        DungeonDifficulty difficulty,
        DungeonEntryFacts facts,
        CancellationToken cancellationToken)
    {
        var entered = await this.EnterPartyAsync(
            [new DungeonRunParticipant(
                new AccountId(0), characterId, Slot: 0, IsLeader: true)],
            dungeonId,
            difficulty,
            facts,
            cancellationToken).ConfigureAwait(false);
        return entered is null
            ? null
            : new DungeonEntry(entered.Layout, entered.Visits[characterId]);
    }

    public async ValueTask<DungeonPartyEntry?> EnterPartyAsync(
        IReadOnlyList<DungeonRunParticipant> participants,
        int dungeonId,
        DungeonDifficulty difficulty,
        DungeonEntryFacts facts,
        CancellationToken cancellationToken)
    {
        var attempt = await TryEnterPartyAsync(participants, dungeonId, facts with { Difficulty = difficulty }, cancellationToken)
            .ConfigureAwait(false);
        return attempt.Entry;
    }

    public async ValueTask<DungeonEntryAttempt> TryEnterPartyAsync(
        IReadOnlyList<DungeonRunParticipant> participants, int dungeonId,
        DungeonEntryFacts facts, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(participants);
        ArgumentNullException.ThrowIfNull(facts);
        if (ancientGate.IsVariant(dungeonId))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DungeonNotFound);
        var options = new DungeonAdmissionOptions
        {
            EnforceOrdinaryOpening = facts.Intent.Kind is DungeonEntryIntentKind.Interactive or DungeonEntryIntentKind.OrdinaryRechallenge,
        };
        return await admission.ExecuteAsync(new(dungeonId, facts, 0, 0, participants), options, async (receipt, ct) =>
        {
            DungeonLayout? layout;
            try { layout = await layouts.ResolveAsync(dungeonId, facts, Random.Shared.Next(), ct).ConfigureAwait(false); }
            catch (InvalidDataException error) { return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message); }
            if (layout is null)
                return DungeonEntryAttempt.Refused(DungeonEntryFailure.DungeonNotFound);
            (layout, var encounterParty) = await ancientGate.TrySelectVariantAsync(layout, facts, participants, Random.Shared.Next(), ct).ConfigureAwait(false);
            var attempt = await EnterGrantedPartyAsync(participants, layout, facts, receipt, ct).ConfigureAwait(false);
            if (encounterParty is { } expectedParty && attempt.Entry?.Change is { } change)
            {
                if (change.Run.PartyKey != expectedParty)
                    return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
                ancientGate.CommitEncounter(change.Run);
            }
            return attempt;
        }, cancellationToken).ConfigureAwait(false);
    }

    public ValueTask<DungeonEntryAttempt> TryEnterPreparedPartyAsync(IReadOnlyList<DungeonRunParticipant> participants,
        DungeonLayout layout, DungeonEntryFacts facts, CancellationToken cancellationToken) =>
        admission.ExecuteAsync(new(layout.DungeonId, facts, 0, 0, participants),
            new() { Mirror = layout.Mode is DungeonRunMode.Mirror, ConsumesFatigue = layout.ConsumesFatigue },
            (receipt, ct) => EnterGrantedPartyAsync(participants, layout, facts, receipt, ct), cancellationToken);

    public ValueTask<DungeonEntryAttempt> EnterGrantedPartyAsync(IReadOnlyList<DungeonRunParticipant> participants,
        DungeonLayout layout, DungeonEntryFacts facts, IDungeonAdmissionReceipt receipt, CancellationToken cancellationToken)
    {
        if (admission.BeginEntry(receipt, participants, layout.DungeonId) is { } refusal)
            return ValueTask.FromResult(refusal);
        return EnterPreparedCoreAsync(participants, layout, facts, cancellationToken);
    }

    private async ValueTask<DungeonEntryAttempt> EnterPreparedCoreAsync(
        IReadOnlyList<DungeonRunParticipant> participants, DungeonLayout layout,
        DungeonEntryFacts facts, CancellationToken cancellationToken)
    {
        var difficulty = facts.Difficulty;
        var runId = DungeonRunId.New();
        var startedAt = clock.GetUtcNow();
        var benefits = await luckyCharacters.CaptureAsync(participants, layout, startedAt, cancellationToken)
            .ConfigureAwait(false);
        participants = benefits.Participants;
        layout = runs.WithGiantDragonCards(participants,
            layout with { LuckyCharactersAtEntry = benefits.Period, IsPractice = facts.IsPractice });
        layout = await captureAntonie.PrepareAsync(layout, participants, startedAt, cancellationToken).ConfigureAwait(false);
        layout = layout with { Placements = await placements.PlanAsync(new(layout, participants, startedAt), cancellationToken).ConfigureAwait(false) };
        var payments = await fatigueCosts.PrepareAsync(participants, layout, isEntry: true, startedAt, cancellationToken)
            .ConfigureAwait(false);
        var burning = BurningMembers(payments);
        if (participants.Any(participant => participant.BurnsFatigue))
            participants = participants.Select(participant => participant with { BurnsFatigue = burning.Contains(participant.CharacterId) })
                .ToArray();
        var initialCell = await cells.CreateAsync(
            new DungeonCellCreationContext(
                runId,
                layout,
                layout.StartCell,
                layout.StartRoomMapId,
                difficulty,
                startedAt,
                participants),
            cancellationToken).ConfigureAwait(false);
        if (!tower.TryReserveOrdinaryEntry(participants.Select(x => x.CharacterId).ToArray()))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.AlreadyInDungeon);
        if (layout.ConsumesFatigue)
            await fatigue.SpendBatchAsync(payments.Select(payment => payment.Charge).ToArray(), cancellationToken).ConfigureAwait(false);
        var change = runs.PreparePartyEntry(
            participants, layout, difficulty, initialCell with { FatigueBurnedBy = burning }, runId, startedAt);
        var createdVisits = participants.ToDictionary(
            participant => participant.CharacterId,
            participant => this.DescribeCreatedCell(
                change.Run with { Participant = participant },
                firstEntry: true));
        return DungeonEntryAttempt.Accepted(new DungeonPartyEntry(layout, createdVisits, change));
    }

    public async ValueTask<DungeonRoomVisit?> MoveAsync(
        CharacterId characterId,
        DungeonRunState current,
        MazeCell target,
        CancellationToken cancellationToken)
        => (await TryMoveAsync(characterId, current, target, cancellationToken).ConfigureAwait(false)).Visit;

    public ValueTask<DungeonMoveAttempt> TryMoveAsync(
        CharacterId characterId, DungeonRunState current, MazeCell target, CancellationToken cancellationToken) =>
        TryMoveCoreAsync(characterId, current, target, false, cancellationToken);

    public async ValueTask<DungeonRoomVisit?> MoveByLostLandItemAsync(CharacterId characterId,
        DungeonRunState current, MazeCell target, CancellationToken token) =>
        (await TryMoveCoreAsync(characterId, current, target, true, token).ConfigureAwait(false)).Visit;

    public ValueTask<DungeonMoveAttempt> FinishSeaChaseAsync(CharacterId characterId,
        DungeonRunState current, uint participantCount, CancellationToken token)
    {
        var latest = runs.Find(characterId);
        if (latest is null || latest.RunId != current.RunId || latest.RoomVersion != current.RoomVersion)
            return ValueTask.FromResult(new DungeonMoveAttempt(null, DungeonMoveFailure.StaleRun));
        if (latest.Layout.Mode is not DungeonRunMode.SeaChase(var plan)
            || latest.Participant is not { IsLeader: true } || participantCount > latest.Participants.Count)
            return ValueTask.FromResult(new DungeonMoveAttempt(null, DungeonMoveFailure.StateRejected));
        var succeeded = participantCount != 0;
        if (latest.ModeState is DungeonRunModeState.SeaChase outcome)
            return ValueTask.FromResult(new DungeonMoveAttempt(null,
                outcome.Succeeded == succeeded ? null : DungeonMoveFailure.StateRejected));

        return TryMoveCoreAsync(characterId, latest, succeeded ? plan.SuccessCell : plan.FailureCell,
            itemWarp: false, token, seaChaseResult: true);
    }

    private async ValueTask<DungeonMoveAttempt> TryMoveCoreAsync(CharacterId characterId,
        DungeonRunState current, MazeCell target, bool itemWarp, CancellationToken cancellationToken,
        bool seaChaseResult = false)
    {
        ArgumentNullException.ThrowIfNull(current);

        DungeonMoveAttempt Refused(DungeonMoveFailure reason)
        {
            if (logger.IsEnabled(LogLevel.Debug))
                logger.LogDebug("Dungeon move refused character={CharacterId} run={RunId} dungeon={DungeonId} room={RoomId} version={RoomVersion} from=({FromX},{FromY}) target=({X},{Y}) reason={Reason}",
                    characterId, current.RunId, current.Layout.DungeonId, current.CurrentRoomMapId, current.RoomVersion,
                    current.CurrentCell.X, current.CurrentCell.Y, target.X, target.Y, reason);
            return new(null, reason);
        }

        // The caller's view can predate a leader departure. Cell preparation reads the current
        // party-backed run view; the existing room version still guards the final move commit.
        var latest = runs.Find(characterId);
        if (latest is null || latest.RunId != current.RunId
            || latest.RoomVersion != current.RoomVersion)
        {
            if (logger.IsEnabled(LogLevel.Debug))
                logger.LogDebug("Dungeon move stale character={CharacterId} expectedRun={ExpectedRunId} actualRun={ActualRunId} expectedVersion={ExpectedVersion} actualVersion={ActualVersion}",
                    characterId, current.RunId, latest?.RunId, current.RoomVersion, latest?.RoomVersion);
            return Refused(DungeonMoveFailure.StaleRun);
        }

        if (!BattleshipGraciaRuleService.AllowsRoomEntry(latest, target))
            return Refused(DungeonMoveFailure.StateRejected);

        var requested = target;
        var trialWarp = false;
        if (!itemWarp && latest.Layout.Mode is DungeonRunMode.HerasTrial trial)
        {
            if (trial.Plan.ResolveMove(latest, target) is not { } destination)
                return Refused(DungeonMoveFailure.StateRejected);
            trialWarp = !latest.Layout.CanTraverse(latest.CurrentCell, destination);
            target = destination;
        }
        var firstEntry = !latest.VisitedCells.Contains(target);
        if (!latest.Layout.Cells.ContainsKey(target))
            return Refused(DungeonMoveFailure.CellNotFound);
        if (itemWarp && latest.Layout.Mode is not DungeonRunMode.LostLand) return Refused(DungeonMoveFailure.StateRejected);
        if (latest.Layout.Mode is DungeonRunMode.Kronos && !latest.IsCleared)
            return Refused(DungeonMoveFailure.StateRejected);
        if (!itemWarp && !trialWarp && !latest.Layout.CanTraverse(latest.CurrentCell, target))
            return Refused(DungeonMoveFailure.Disconnected);
        if (latest.Layout.IsSeaChaseOpening(latest.CurrentCell) && latest.Layout.Mode is DungeonRunMode.SeaChase(var chase)
            && (!latest.ReadyParticipants.Contains(characterId) || (!seaChaseResult && target == chase.SuccessCell)))
            return Refused(DungeonMoveFailure.StateRejected);

        DungeonCellSeed? preparedCell = null;
        IReadOnlyList<DungeonFatiguePayment> payments = [];
        if (firstEntry)
        {
            var selected = await layouts.SelectMapAsync(latest.Layout, itemWarp || trialWarp ? null : latest.CurrentCell, target, cancellationToken)
                .ConfigureAwait(false);
            if (selected.MapId is not { } mapId) return Refused(DungeonMoveFailure.NoCompatibleMap);
            if (logger.IsEnabled(LogLevel.Debug))
                logger.LogDebug("Dungeon move preparing character={CharacterId} run={RunId} version={RoomVersion} target=({X},{Y}) map={MapId} firstEntry={FirstEntry}",
                    characterId, latest.RunId, latest.RoomVersion, target.X, target.Y, mapId, firstEntry);
            preparedCell = await cells.CreateAsync(
                new DungeonCellCreationContext(
                    latest.RunId,
                    latest.Layout,
                    target,
                    mapId,
                    latest.Difficulty,
                    latest.StartedAt,
                    latest.Participants),
                cancellationToken).ConfigureAwait(false);
            payments = await fatigueCosts.PrepareAsync(latest.Participants, latest.Layout, isEntry: false,
                clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
            preparedCell = preparedCell with { FatigueBurnedBy = BurningMembers(payments) };
        }

        var entered = itemWarp
            ? runs.TryMoveByLostLandItem(characterId, latest.RunId, latest.RoomVersion, target, preparedCell)
            : seaChaseResult
                ? runs.TryMoveBySeaChaseResult(characterId, latest.RunId, latest.RoomVersion, target, preparedCell)
                : runs.TryMove(characterId, latest.RunId, latest.RoomVersion, requested, preparedCell);
        if (entered is null) return Refused(DungeonMoveFailure.StateRejected);
        if (logger.IsEnabled(LogLevel.Debug))
            logger.LogDebug("Dungeon move accepted character={CharacterId} run={RunId} dungeon={DungeonId} room={RoomId} version={RoomVersion} firstEntry={FirstEntry} actors={ActorCount} objects={ObjectCount}",
                characterId, entered.RunId, entered.Layout.DungeonId, entered.CurrentRoomMapId, entered.RoomVersion,
                firstEntry, entered.CurrentCellState.Actors.Count, entered.CurrentCellState.Objects.Count);
        if (firstEntry && entered.Layout.ConsumesFatigue && entered.Layout.EntryOnlyFatigue is null)
        {
            var activeMembers = entered.Participants.Select(participant => participant.CharacterId).ToHashSet();
            await fatigue.SpendBatchAsync(payments.Select(payment => payment.Charge)
                .Where(charge => activeMembers.Contains(charge.Character)).ToArray(), cancellationToken).ConfigureAwait(false);
        }
        return new(this.DescribeCreatedCell(entered, firstEntry), null);
    }

    private static ImmutableHashSet<CharacterId> BurningMembers(IReadOnlyList<DungeonFatiguePayment> payments) =>
        payments.Where(payment => payment.BurnsFatigue).Select(payment => payment.Charge.Character).ToImmutableHashSet();

    private DungeonRoomVisit DescribeCreatedCell(DungeonRunState run, bool firstEntry)
    {
        var cell = run.CurrentCellState;
        if (!firstEntry)
        {
            // A21's revisit builder does not recreate actors or floor objects client-side. The
            // domain mirror remains the complete, reused cell above; only this wire projection is
            // empty.
            return new DungeonRoomVisit(run, firstEntry, [], [], cell.FirstActorSequence);
        }

        var actors = cell.Actors
            .Select(actor => new RoomActorDescription(actor.Actor, actor.IsAiCharacter)
                { IsHellTemplate = actor.IsHellTemplate, HellOrder = actor.HellOrder,
                    ObjectTemplateOwner = actor.ObjectTemplateOwner, ObjectTemplateIndex = actor.ObjectTemplateIndex })
            .ToArray();
        var floor = cell.GroundItems
            .Where(item => item.Source.Kind == DungeonGroundItemSourceKind.DeclaredObject)
            .Select(item => new FloorDropDescription(
                new GroundDrop(
                    item.Number,
                    new DungeonRoomDrop(
                        item.Source.ObjectIndex!.Value,
                        item.ItemId,
                        item.Durability,
                        item.Count)),
                item.IsEquipment))
            .ToArray();
        return new DungeonRoomVisit(run, firstEntry, actors, floor, cell.FirstActorSequence);
    }
}
