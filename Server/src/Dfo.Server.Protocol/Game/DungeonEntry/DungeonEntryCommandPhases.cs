using Dfo.Server.Abstractions.Execution;
using System.Collections.Immutable;
using System.Text;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.Dungeons;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;
using Microsoft.Extensions.Logging;

using Dfo.Server.Protocol.Game.Party;

namespace Dfo.Server.Protocol.Game.DungeonEntry;

internal sealed partial class DungeonEntryCoordinator
{
    private async ValueTask EnterOrdinaryAsync(
        CommandExecutionContext execution,
        NetworkConnectionId requesterConnection,
        SelectedSessionIdentity requester,
        SelectCharacterResult requesterRuntime,
        PartySnapshot roster,
        SelectDungeonRequest message,
        DungeonEntryFacts facts,
        bool raidChannel,
        CancellationToken cancellationToken,
        bool directFromTown = false)
    {
        var mirror = message.MirrorQuestId is not null;
        ValueTask RefuseAsync(NetworkConnectionId connection, byte code, byte slot, CancellationToken ct) =>
            directFromTown ? YundyRunEntryNoticeAsync(connection, code switch
            {
                0xF5 => "活动未开放。",
                SelectDungeonRefusal.LevelTooLow => "需要达到 17 级。",
                SelectDungeonRefusal.DailyEntryLimitReached => "本账号今日入场次数已用完。",
                _ => "当前无法进入，请检查角色状态和活动地图配置。",
            }, ct) : this.RefuseAsync(connection, code, slot, ct, mirror);
        ValueTask RefuseCurrentRequesterAsync(NetworkConnectionId connection, SelectedSessionIdentity owner, CancellationToken ct) =>
            sessions.IsInWorld(owner)
                ? RefuseAsync(connection, SelectDungeonRefusal.SelectionCohortUnavailable, 0, ct) : ValueTask.CompletedTask;
        var attachments = await ResolveAttachmentsAsync(
            requester, requesterRuntime, roster, cancellationToken).ConfigureAwait(false);
        if (attachments.BlockedSlot is { } blockedSlot)
        {
            await RefuseAsync(requesterConnection, SelectDungeonRefusal.SelectionCohortUnavailable, blockedSlot,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        var capturedConnections = attachments.Members.ToDictionary(value => value.Session, value => CaptureEntryConnection(value.Session));
        var participants = attachments.Members
            .Select(value => new DungeonRunParticipant(
                value.Session.AccountId,
                value.Session.CharacterId,
                value.Slot,
                value.Session.CharacterId == requester.CharacterId))
            .ToArray();
        var previousRuns = participants.ToDictionary(
            participant => participant.CharacterId,
            participant => runs.Find(participant.CharacterId));
        var entry = new DungeonEntryContext(message.DungeonId, facts, message.RequestMode, message.PracticeMode, participants, message.MirrorQuestId)
        {
            IsRaidChannel = raidChannel,
        };
        var protectedMembers = attachments.Members.Select(value => value.Session == requester
            ? CaptureParticipant(value.Session) : new SelectedSessionRecipient(value.Session, null)).ToArray();
        var attempt = await workUnits.WriteAsync(execution, new("dungeon-entry", protectedMembers),
            (_, ct) => entries.EnterAsync(entry, ct), cancellationToken).ConfigureAwait(false);
        var entered = attempt.Entry;
        if (entered is null)
        {
            if (attempt.Failure is not null)
            {
                var error = mirror ? DungeonEntryRefusalCodes.ForMirror(attempt.Failure.Value)
                    : DungeonEntryRefusalCodes.For(attempt.Failure.Value, message.RequestMode == 1);
                logger.Log(attempt.Failure is DungeonEntryFailure.ConfigurationInvalid or DungeonEntryFailure.HellConfigurationInvalid
                        ? LogLevel.Warning : LogLevel.Debug, "Dungeon {DungeonId} entry refused: {Failure}, code=0x{ErrorCode:X2}, memberSlot={BlockedSlot}, requestedDifficulty={RequestedDifficulty}, detail={Detail}",
                    message.DungeonId, attempt.Failure, error, attempt.BlockedSlot ?? 0, message.Difficulty, attempt.Detail);
                if (!mirror && attempt.Failure == DungeonEntryFailure.MissingOrdinaryMapOpening
                    && attachments.Members.Count > 1 && attempt.BlockedSlot is { } slot
                    && attachments.Members.FirstOrDefault(member => member.Slot == slot).Runtime is { } blocked)
                {
                    var name = Encoding.UTF8.GetString(blocked.Character.Identity.Name);
                    var notice = new GameServerNoticeMessage(
                        $"队员[{name}]尚未解锁该地下城，无法进入。", GameServerNoticeModes.ChatLine);
                    var peers = attachments.Members.Where(member => member.Session != requester)
                        .Select(member => GameExplicitMessageTarget.ForSession(member.Session, [notice])).ToArray();
                    await outbox.RegisterExplicitAsync(requesterConnection,
                        new GameExplicitMessageDelivery([new SelectDungeonRefusal(error, slot), notice], peers),
                        cancellationToken).ConfigureAwait(false);
                }
                else
                    await RefuseAsync(requesterConnection, error, attempt.BlockedSlot ?? 0, cancellationToken).ConfigureAwait(false);
                return;
            }
            logger.LogWarning(
                "Select dungeon {ConnectionId}: the archive declares no enterable dungeon "
                    + "{DungeonId}, refusing",
                requesterConnection,
                message.DungeonId);
            await RefuseAsync(requesterConnection, SelectDungeonRefusal.DungeonNotFound, 0,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        var leaderVisit = entered.Visits[requester.CharacterId];
        var runId = leaderVisit.Run.RunId;
        var change = entered.Change ?? new DungeonEntryChange(
            DungeonEntryChangeKind.Prepared,
            leaderVisit.Run,
            leaderVisit.Run.EntryRevision,
            participants.OrderBy(value => value.Slot).Select(value => value.CharacterId).ToArray());
        var preparedRevision = change.Revision;
        var semanticRecipients = change.Recipients.ToHashSet();
        if (change.Run.RunId != runId
            || semanticRecipients.Count != attachments.Members.Count
            || attachments.Members.Any(value => !semanticRecipients.Contains(value.Session.CharacterId)))
        {
            await RollbackEntryAsync(runId, preparedRevision, participants).ConfigureAwait(false);
            await RefuseCurrentRequesterAsync(requesterConnection, requester, cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        // Each run the members were still in is left once, before the new run's audience is registered. The
        // snapshots of one run were all read in the same pass above and differ only in the member's own view,
        // which no finish reads.
        foreach (var leaving in attachments.Members
            .Where(member => previousRuns[member.Session.CharacterId] is { } previous && previous.RunId != runId)
            .GroupBy(member => previousRuns[member.Session.CharacterId]!.RunId))
        {
            var previous = previousRuns[leaving.First().Session.CharacterId]!;
            await dungeonDepartures.DepartAsync(new(previous.RunId, DungeonDepartureReason.NewRun, previous,
                    leaving.Select(member => new DungeonDepartingMember(member.Session.CharacterId, member.Session, true)).ToArray()),
                cancellationToken).ConfigureAwait(false);
        }

        var requireRunMatch = entered.Change is not null;
        var observed = ObserveCurrentCohort(
            attachments.Members, runId, change.Run.RoomVersion, requireRunMatch);
        if (observed.Status != CohortStatus.Current)
        {
            if (observed.Status == CohortStatus.InvalidGeneration)
                await RollbackEntryAsync(runId, preparedRevision, participants).ConfigureAwait(false);
            await RefuseCurrentRequesterAsync(requesterConnection, requester, cancellationToken)
                .ConfigureAwait(false);
            return;
        }
        change = observed.Change ?? change;

        var layout = entered.Layout;
        var deliveries = new List<(SelectedSessionIdentity Session, IReadOnlyList<IGameServerMessage> Frames)>();
        try
        {
            departureSink.Register(runId, attachments.Members.Select(value => value.Session).ToArray());

            var refreshed = new Dictionary<CharacterId, SelectCharacterResult>();
            foreach (var attachment in attachments.Members.OrderBy(value => value.Slot))
            {
                refreshed[attachment.Session.CharacterId] = await currentState
                    .RefreshAsync(attachment.Runtime, cancellationToken).ConfigureAwait(false);
            }

            var orderedAttachments = attachments.Members.OrderBy(value => value.Slot).ToArray();
            var allWireUserIds = orderedAttachments
                .Select(value => value.Session.WireUserId)
                .ToImmutableArray();
            var hostSlot = orderedAttachments.Single(value =>
                value.Session.CharacterId == participants.Single(participant => participant.IsLeader).CharacterId).Slot;

            // The entry committed: the whole cohort's selection is spent, the requester's included.
            // A peer that held none never saw the selection screen.
            HashSet<SelectedSessionIdentity> lackedSelectionPreludes = [];
            foreach (var member in orderedAttachments)
                if (entryIntents.Consume(member.Session) is null && member.Session != requester)
                    lackedSelectionPreludes.Add(member.Session);
            var selectionHellInterest = 0u;
            var selectionAncientGateInterest = 0u;
            if (roster.HellInterest != 0 || roster.AncientGateInterest != 0)
            {
                var currentRoster = parties.FindParty(roster.LeaderMember.Character);
                if (currentRoster.Key == roster.Key)
                {
                    selectionHellInterest = currentRoster.HellInterest;
                    selectionAncientGateInterest = currentRoster.AncientGateInterest;
                }
            }

            // Keep the projection in party slot order ahead of the map load.
            var ordinaryNonPractice = layout.Mode.Kind is (DungeonRunKind.Ordinary or DungeonRunKind.AncientGate or DungeonRunKind.SeaChase) && message.PracticeMode == 0;
            var entryWeakness = ordinaryNonPractice && orderedAttachments.Length > 1
                ? orderedAttachments.ToDictionary(
                    member => member.Session.CharacterId, member => weakness.For(member.Session.CharacterId).Value)
                : null;
            var supportRelations = ordinaryNonPractice
                ? orderedAttachments.SelectMany(member =>
                    (refreshed[member.Session.CharacterId].Account?.Relations.CharacterRelations ?? [])
                    .Where(relation => relation.OwnerCharacterId == member.Session.CharacterId
                        && StateSynchronizationPayloadCodec.CanEncodeSupportSkills(relation))).ToArray()
                : [];
            foreach (var receiver in orderedAttachments)
            {
                var visit = entered.Visits[receiver.Session.CharacterId];
                var lackedSelectionPrelude = lackedSelectionPreludes.Contains(receiver.Session);
                var receiverFirst = orderedAttachments
                    .OrderBy(value => value.Session.CharacterId == receiver.Session.CharacterId ? 0 : 1)
                    .ThenBy(value => value.Slot)
                    .ToArray();
                var frames = new List<IGameServerMessage>();
                // A21 projects the receiver first, then peers in stable party-slot order. Only
                // peer USERINFO bodies receive the routing uid at +3; the self body keeps zero.
                foreach (var source in receiverFirst)
                {
                    var sourceState = refreshed[source.Session.CharacterId];
                    var equipment = sourceState.CharacterInventory.Containers
                        .SingleOrDefault(value => value.ContainerType ==
                            Dfo.Server.Data.Inventory.InventoryContainerType.Equipment)
                        ?.Items ?? [];
                    var isPeer = source.Session.CharacterId != receiver.Session.CharacterId;
                    frames.Add(new ExtendedUserStateMessage(
                        sourceState.Character,
                        sourceState.CharacterEntry.Public,
                        sourceState.CharacterEntry.Skills,
                        equipment,
                        sourceState.World.PreparedAt,
                        isPeer ? source.Session.WireUserId : null,
                        isPeer && entryWeakness is not null ? entryWeakness[source.Session.CharacterId] : (byte)100));
                }

                frames.AddRange(await HousingCurrentProjection.ReadAsync(housing, receiver.Session, cancellationToken).ConfigureAwait(false));
                frames.Add(new EnterSelectDungeonAcknowledgement());
                if (visit.Run.Layout.LuckyCharactersAtEntry is { Revision: > 0 } lucky
                    && visit.Run.Participant is { } entrant)
                {
                    frames.Add(new Dfo.Server.Protocol.Game.LuckyCharacter.LuckyCharacterListMessage(lucky));
                    frames.Add(new SkillStateMessage(refreshed[receiver.Session.CharacterId].CharacterEntry.Skills));
                    frames.Add(FatigueAccelerationStateMessage.FromBurning(entrant.BurnsFatigue));
                }
                frames.Add(new UserStateNotification(allWireUserIds, 0x01));
                frames.Add(new UdpHostNotification(hostSlot));

                var currentProgress = await characters.Get(receiver.Session.CharacterId)
                    .ProgressAsync(cancellationToken).ConfigureAwait(false);
                if (currentProgress is null)
                {
                    await RollbackEntryAsync(runId, preparedRevision, participants).ConfigureAwait(false);
                    return;
                }
                if (directFromTown || lackedSelectionPrelude || visits.DefersSelectionState(currentProgress.Level, refreshed[receiver.Session.CharacterId].Character.TutorialCompleted))
                {
                    frames.Add(new EnterSelectDungeonNotification(allWireUserIds, HellInterest: selectionHellInterest,
                        AncientGateInterest: selectionAncientGateInterest));
                }

                if (layout.Mode is DungeonRunMode.AncientGate)
                    frames.Add(new AncientGateInterestNotification(0));
                if (layout.Mode is DungeonRunMode.Mirror { Plan: var mission })
                    frames.Add(new Dfo.Server.Protocol.Game.MirrorDungeonEntry.MirrorDungeonMissionNotification(mission.QuestId));
                frames.Add(supportRelations.Length == 0
                    ? new SupportTagNotification()
                    : new SupportCharacterStateMessage(supportRelations, refreshed[receiver.Session.CharacterId].World.PreparedAt));
                foreach (var debit in entered.InventoryChanges.Where(x => x.CharacterId == receiver.Session.CharacterId))
                {
                    var slot = A21InventoryLayout.ToGameSlot(debit.Slot);
                    frames.Add(debit.Remaining is { } remaining
                        ? new InventoryDeltaMessage(slot.Space, [new Dfo.Server.Data.Inventory.InventoryItemState(null, slot.Index, remaining)], refreshed[receiver.Session.CharacterId].World.PreparedAt)
                        : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, refreshed[receiver.Session.CharacterId].World.PreparedAt));
                }
                if (layout.Mode is DungeonRunMode.Guardian { Plan: var guardianPlan })
                {
                    frames.Add(new Dfo.Server.Protocol.Game.GuardianAltar.GuardianAltarStageInfoMessage(guardianPlan));
                    frames.Add(new Dfo.Server.Protocol.Game.GuardianAltar.GuardianAltarMapMessage(visit.Run, guardianPlan));
                }
                else if (layout.Mode is DungeonRunMode.Altar { Plan: var altar })
                {
                    frames.Add(new Dfo.Server.Protocol.Game.Altar.AltarInfoMessage(layout.DungeonId, altar.Kind));
                    frames.Add(new Dfo.Server.Protocol.Game.Altar.AltarMapMessage(visit.Run));
                    frames.Add(GameInventoryDelivery.CarriedGoldNotification(
                        await characters.Get(receiver.Session.CharacterId).GoldAsync(cancellationToken).ConfigureAwait(false),
                        refreshed[receiver.Session.CharacterId].World.PreparedAt));
                }
                else if (layout.Mode is DungeonRunMode.Tournament { Plan: var tournament })
                {
                    frames.Add(new Dfo.Server.Protocol.Game.Tournament.TournamentInfoMessage(tournament));
                    frames.Add(new Dfo.Server.Protocol.Game.Tournament.TournamentMapMessage(tournament));
                }
                else
                {
                    frames.Add(new DungeonInfoNotification(layout, leaderVisit.Run.Difficulty));
                    if (DungeonEntranceProjection.IconsFor(layout) is { } icons) frames.Add(icons);
                    frames.Add(new StartMapNotification(
                        roster.IsVirtual ? visit.Run with { Participant = null } : visit.Run,
                        FirstEntry: true,
                        visit.Actors,
                        visit.FirstActorSequence,
                        FloorPieceValues.Describe(visit.Run, visit.FloorDrops)));
                }
                if (layout.Mode is DungeonRunMode.Despair { Plan: var tower } && despair.PresentsFloorApc(tower.Floor))
                {
                    var view = refreshed[receiver.Session.CharacterId];
                    var equipment = view.CharacterInventory.Containers.SingleOrDefault(x => x.ContainerType ==
                        Dfo.Server.Data.Inventory.InventoryContainerType.Equipment)?.Items ?? [];
                    var appearance = (view.CharacterEntry.Public.Display
                        ?? throw new InvalidDataException("Refreshed character view has no resolved appearance.")).Parts;
                    frames.Add(new DespairApcInfoNotification(0, view.Character, appearance, equipment));
                    frames.Add(new DespairApcInfoNotification(checked((byte)tower.Floor), view.Character, appearance, equipment));
                }
                if (CharacterBuffs.DungeonBuffProjection.GiantDragonEntry(visit.Run, receiver.Session.CharacterId) is { } spentCard)
                    frames.Add(spentCard);
                if (HellPartyProjection.For(visit.Run) is { } hellInfo) frames.Add(hellInfo);
                var at = clock.GetUtcNow();
                frames.Add(new Fatigue.FatigueNotification(await fatigue.BalanceOfAsync(receiver.Session.CharacterId, cancellationToken).ConfigureAwait(false)));
                frames.AddRange(HotTime.HotTimeClientProjection.Frames(
                    await hotTime.ReadBuffAsync(receiver.Session, at, cancellationToken).ConfigureAwait(false)));
                deliveries.Add((receiver.Session, frames));
            }

            observed = ObserveCurrentCohort(
                attachments.Members, runId, change.Run.RoomVersion, requireRunMatch);
            if (observed.Status != CohortStatus.Current)
            {
                if (observed.Status == CohortStatus.InvalidGeneration)
                    await RollbackEntryAsync(runId, preparedRevision, participants).ConfigureAwait(false);
                await RefuseCurrentRequesterAsync(requesterConnection, requester, cancellationToken)
                    .ConfigureAwait(false);
                return;
            }
            change = observed.Change ?? change;
        }
        catch
        {
            await RollbackEntryAsync(runId, preparedRevision, participants).ConfigureAwait(false);
            throw;
        }

        observed = ObserveCurrentCohort(
            attachments.Members, runId, change.Run.RoomVersion, requireRunMatch);
        if (observed.Status != CohortStatus.Current)
        {
            if (observed.Status == CohortStatus.InvalidGeneration)
                await RollbackEntryAsync(runId, preparedRevision, participants).ConfigureAwait(false);
            await RefuseCurrentRequesterAsync(requesterConnection, requester, cancellationToken)
                .ConfigureAwait(false);
            return;
        }
        change = observed.Change ?? change;

        // Frame preparation may have awaited persistence while the instance advanced. Rewrite
        // the receiver-specific run view from the latest snapshot before any batch is sent;
        // room content is unchanged because ObserveCurrentCohort requires the same room.
        for (var index = 0; index < deliveries.Count; index++)
        {
            var delivery = deliveries[index];
            var currentRun = roster.IsVirtual
                ? change.Run with { Participant = null }
                : change.Run with
                {
                    Participant = change.Run.Participants.Single(value =>
                        value.CharacterId == delivery.Session.CharacterId),
                };
            deliveries[index] = (
                delivery.Session,
                delivery.Frames.Select(frame => frame is StartMapNotification start
                    ? start with { Run = currentRun }
                    : frame).ToArray());
        }

        try
        {
            // Every participant is required. Followers go first so a failed peer cannot leave
            // the requesting leader believing that the whole cohort entered successfully.
            // XO-1: their batches are delivered before the requester's; a follower whose delivery
            // fails is closed alone and the requester's batch still goes (BestEffort, VC-3).
            // The group ends with the requester's batch, before the town departure below.
            using (ordering.Begin("XO-1 party dungeon entry", OutboundDelivery.BestEffort))
            {
                var delivered = new List<SelectedSessionIdentity>();
                foreach (var delivery in deliveries
                    .OrderBy(value => value.Session == requester ? 1 : 0))
                {
                    try
                    {
                        await outbox.RegisterExplicitAsync(
                            delivery.Session.ConnectionId,
                            new GameExplicitMessageDelivery(delivery.Frames, []),
                            cancellationToken).ConfigureAwait(false);
                        delivered.Add(delivery.Session);
                    }
                    catch
                    {
                        // A batch already registered is still delivered when the job ends (RQ-031(c)).
                        // If a later recipient's batch cannot be registered (its encoding or endpoint
                        // check fails), isolate every generation that may already hold START_MAP so
                        // none can continue against an aborted server instance.
                        await IsolatePartialCohortAsync(
                            [.. delivered, delivery.Session], capturedConnections).ConfigureAwait(false);
                        throw;
                    }
                }
            }
        }
        catch
        {
            await RollbackEntryAsync(runId, preparedRevision, participants).ConfigureAwait(false);
            throw;
        }

        // Town memberships are removed right after the dungeon delivery, before any other job runs.
        await TownDepartureProjection.TownProjectDeparturesAsync(sessions, townAreas, projections, projectionState, currentViews, parties,
            transit.LeaveTown(attachments.Members.Select(attachment => attachment.Session).ToArray(), TownAreaDepartureReason.DungeonEntry),
            cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Select dungeon {ConnectionId}: projected run={RunId} revision={Revision} "
                + "participants={ParticipantCount} dungeon={DungeonId} difficulty={Difficulty} requestedDifficulty={RequestedDifficulty} intent={Intent} "
                + "maze={MazeIndex} size={Width}x{Height} startMap={StartMap} purpose={Purpose} quest={QuestId}",
            requesterConnection,
            runId.Value,
            change.Revision,
            participants.Length,
            layout.DungeonId,
            leaderVisit.Run.Difficulty,
            message.Difficulty, facts.Intent, layout.MazeIndex, layout.Width, layout.Height, layout.StartRoomMapId,
            layout.Purpose.Kind, layout.Purpose.QuestId);
        if (layout.Mode is DungeonRunMode.LostLand && logger.IsEnabled(LogLevel.Debug))
        {
            logger.LogDebug("LostLand entry registered connection={ConnectionId} run={RunId} seed={Seed} room={RoomId} floorCount={FloorCount}",
                requesterConnection, runId, layout.Seed, leaderVisit.Run.CurrentRoomMapId, leaderVisit.FloorDrops.Count);
            foreach (var piece in FloorPieceValues.Describe(leaderVisit.Run, leaderVisit.FloorDrops))
                logger.LogDebug("LostLand entry floor registered connection={ConnectionId} run={RunId} number={Number} item={ItemId} count={ItemCount} wireValue={WireValue}",
                    requesterConnection, runId, piece.Number, piece.Drop.ItemId, piece.Drop.Count, piece.WireValue);
        }
    }

    private CohortObservation ObserveCurrentCohort(
        IReadOnlyList<(SelectedSessionIdentity Session, SelectCharacterResult Runtime, byte Slot)> members,
        DungeonRunId runId,
        long expectedRoomVersion,
        bool requireRunMatch)
    {
        foreach (var member in members)
        {
            if (!sessions.IsInWorld(member.Session))
                return new CohortObservation(CohortStatus.InvalidGeneration, null);
        }

        // Lightweight legacy protocol test doubles return no entry change and may not own the
        // run. A production change proves that the run service is authoritative.
        if (!requireRunMatch)
            return new CohortObservation(CohortStatus.Current, null);

        var latest = runs.FindEntryChange(members[0].Session.CharacterId);
        if (latest is null || latest.Run.RunId != runId)
            return new CohortObservation(CohortStatus.InvalidGeneration, null);

        var recipients = latest.Recipients.ToHashSet();
        if (latest.Run.RoomVersion != expectedRoomVersion
            || recipients.Count != members.Count
            || members.Any(member => !recipients.Contains(member.Session.CharacterId)))
        {
            return new CohortObservation(CohortStatus.SupersededSameRun, latest);
        }

        foreach (var member in members)
        {
            var current = runs.Find(member.Session.CharacterId);
            if (current is null || current.RunId != runId)
                return new CohortObservation(CohortStatus.InvalidGeneration, null);
            if (current.RoomVersion != latest.Run.RoomVersion
                || current.EntryRevision != latest.Revision)
            {
                return new CohortObservation(CohortStatus.SupersededSameRun, latest);
            }
        }

        return new CohortObservation(CohortStatus.Current, latest);
    }

    private async ValueTask<EntryAttachments> ResolveAttachmentsAsync(
        SelectedSessionIdentity requester,
        SelectCharacterResult requesterRuntime,
        PartySnapshot roster,
        CancellationToken cancellationToken)
    {
        var members = new List<(SelectedSessionIdentity Session, SelectCharacterResult Runtime, byte Slot)>();
        foreach (var member in roster.Members.OrderBy(value => value.Slot))
        {
            var current = sessions.TryGetInWorld(member.CharacterId, out var inWorld) ? inWorld : null;
            var runtime = current is null ? null
                : await currentViews.TryLoadAsync(current, cancellationToken).ConfigureAwait(false);
            if (current is null
                || current.AccountId != member.Character.AccountId
                || current.WireUserId != member.WireUserId
                || runtime is null)
            {
                return new EntryAttachments([], member.Slot);
            }

            if (members.Any(value =>
                    value.Session.CharacterId == current.CharacterId
                    || value.Session.WireUserId == current.WireUserId
                    || value.Session.ConnectionId == current.ConnectionId))
            {
                return new EntryAttachments([], member.Slot);
            }
            members.Add((current, runtime, member.Slot));
        }

        return members.Any(value => value.Session == requester)
            ? new EntryAttachments(members, null)
            : new EntryAttachments([], 0);
    }

    // The abort is a compensation that must finish even for a cancelled command, as the direct abort itself does,
    // so its departure is not handed the command's token.
    private async ValueTask RollbackEntryAsync(
        DungeonRunId runId,
        long preparedRevision,
        IReadOnlyList<DungeonRunParticipant> participants)
    {
        var recipients = participants.Select(value => value.CharacterId).ToArray();
        if (!runs.TryAbortEntry(runId, preparedRevision, recipients))
            return;
        await dungeonDepartures.DepartAsync(new(runId, DungeonDepartureReason.EntryAbort, null,
                participants.Select(participant => new DungeonDepartingMember(participant.CharacterId, null, true)).ToArray()),
            CancellationToken.None).ConfigureAwait(false);
    }

    private async ValueTask IsolatePartialCohortAsync(
        IReadOnlyList<SelectedSessionIdentity> sessions, IReadOnlyDictionary<SelectedSessionIdentity, NetworkConnectionContext?> capturedConnections)
    {
        foreach (var session in sessions.Distinct())
        {
            await CloseEntryAsync(session, capturedConnections[session]).ConfigureAwait(false);
        }
    }

    private ValueTask RefuseCurrentRequesterAsync(
        NetworkConnectionId connectionId,
        SelectedSessionIdentity requester,
        CancellationToken cancellationToken) =>
        sessions.IsInWorld(requester)
            ? RefuseAsync(connectionId, SelectDungeonRefusal.SelectionCohortUnavailable, 0, cancellationToken)
            : ValueTask.CompletedTask;

    private ValueTask RefuseAsync(
        NetworkConnectionId connectionId,
        byte errorCode,
        byte context,
        CancellationToken cancellationToken, bool mirror = false) =>
        outbox.RegisterExplicitAsync(
            connectionId,
            new GameExplicitMessageDelivery([new SelectDungeonRefusal(errorCode, context, mirror)], []),
            cancellationToken);

    private sealed record EntryAttachments(
        IReadOnlyList<(SelectedSessionIdentity Session, SelectCharacterResult Runtime, byte Slot)> Members,
        byte? BlockedSlot);

    private sealed record CohortObservation(
        CohortStatus Status,
        DungeonEntryChange? Change);

    private enum CohortStatus
    {
        Current,
        InvalidGeneration,
        SupersededSameRun,
    }
}
