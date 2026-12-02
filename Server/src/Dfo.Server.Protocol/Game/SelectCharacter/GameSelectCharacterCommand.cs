using Dfo.Server.Data.Accounts;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Transactions;
using System.Runtime.ExceptionServices;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.PvpTotalMatchTeam;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.SelectCharacter;

public sealed record GameSelectCharacterCommand(NetworkDispatchContext Dispatch, SelectCharacterRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}
internal sealed partial class GameSelectCharacterCommandHandler : ICommandHandler<GameSelectCharacterCommand, bool>
{
    private readonly ILogger logger;
    private readonly TimeProvider clock;

    private readonly IOnlineUserQueryDomainService users;
    private readonly IChannelEntryDomainService channels;
    private readonly ISelectedCharacterStateMessageFactory stateMessages;
    private readonly ISelectedSessionDomainService selectedSessions;
    private readonly IGameCommandOutbox outbox;
    private readonly ICommandConnectionClosures closures;
    private readonly ICommandSessionDeparture departure;
    private readonly ICommandWorkUnits units;
    private readonly ISelectCharacterPreparationDomainService preparation;
    private readonly ISelectCharacterEntryInventoryDomainService inventoryEntry;
    private readonly ISelectCharacterSessionEntryDomainService sessionEntry;
    private readonly IExpiredCharacterItemCleanupDomainService expiredItems;
    private readonly IQuestHelperPuppetDomainService puppets;
    private readonly IMarriageHousingDomainService housingEntry;
    private readonly SelectCharacterDeliveryOptions delivery;
    private readonly ICharacterRelationQueryDomainService relations;
    private readonly ICharacterIdentityQueryDomainService identities;
    private readonly IPvpRecordDomainService pvpRecords;
    private readonly IPvpTotalMatchTeamDomainService pvpTotalMatchTeams;
    private readonly IPvpTotalMatchRepresentativeSwitchDomainService representativeSwitch;
    private readonly SessionEntryCoordinator coordinator;
    private readonly ISessionEntryBody body;
    public GameSelectCharacterCommandHandler(IOnlineUserQueryDomainService users, IChannelEntryDomainService channels,
        ISelectedCharacterStateMessageFactory stateMessages, ISelectedSessionDomainService selectedSessions,
        IGameCommandOutbox outbox, ICommandConnectionClosures closures,
        ICommandSessionDeparture departure, ICommandWorkUnits units, ISelectCharacterPreparationDomainService preparation,
        ISelectCharacterEntryInventoryDomainService inventoryEntry, ISelectCharacterSessionEntryDomainService sessionEntry,
        IExpiredCharacterItemCleanupDomainService expiredItems, IQuestHelperPuppetDomainService puppets,
        IMarriageHousingDomainService housingEntry, ILogger<GameSelectCharacterCommandHandler> logger,
        SelectCharacterDeliveryOptions delivery, TimeProvider clock,
        ICharacterRelationQueryDomainService relations, ICharacterIdentityQueryDomainService identities,
        IPvpRecordDomainService pvpRecords, IPvpTotalMatchTeamDomainService pvpTotalMatchTeams,
        IPvpTotalMatchRepresentativeSwitchDomainService representativeSwitch,
        SessionEntryCoordinator coordinator, ISessionEntryBody body)
    {
        this.logger = logger; this.clock = clock;
        this.users=users; this.channels=channels; this.stateMessages=stateMessages; this.selectedSessions=selectedSessions;
        this.outbox=outbox; this.closures=closures; this.departure=departure; this.units=units; this.preparation=preparation;
        this.inventoryEntry=inventoryEntry; this.sessionEntry=sessionEntry;
        this.expiredItems=expiredItems; this.puppets=puppets; this.housingEntry=housingEntry; this.delivery=delivery;
        this.relations = relations; this.identities = identities;
        this.pvpRecords = pvpRecords;
        this.pvpTotalMatchTeams = pvpTotalMatchTeams;
        this.representativeSwitch = representativeSwitch;
        this.coordinator = coordinator;
        this.body = body;
    }
    private bool SendsFramesAfterTheCompletionMarker =>
        delivery.SendsFramesAfterTheCompletionMarker;

    public async ValueTask<bool> HandleAsync(
        CommandExecutionContext execution, GameSelectCharacterCommand command,
        CancellationToken cancellationToken)
    {
        var context = command.Dispatch; var message = command.Input;
        if (!users.TryGetByConnection(context.Connection.ConnectionId, out var onlineUser)
            || onlineUser?.AccountId is not { } accountId)
        {
            throw new InvalidOperationException(
                $"Game connection '{context.Connection.ConnectionId}' is not authenticated.");
        }

        var channel = await channels
            .ResolveAsync(context.Connection.ListenerPort, cancellationToken)
            .ConfigureAwait(false);
        // RETURN_SELECT_CHARACTER already sent the roster that started this automatic selection.
        // While the A21 representative index is still pending, another roster restarts selection.
        var refreshRoster = !(representativeSwitch.Consume(context.Connection, accountId, message.RosterIndex)
            && channel.IsPvp && selectedSessions.Find(accountId) is null);
        var pendingCloses = new List<NetworkConnectionId>();
        SelectedSessionIdentity? session = null;
        ExceptionDispatchInfo? failure = null;
        var expiredItemCleanupRejected = false;
        try
        {
            var prepared = await PrepareSessionAsync(execution, accountId, message.RosterIndex, channel,
                context.Connection.ConnectionId, onlineUser.Generation, cancellationToken).ConfigureAwait(false);
            session = prepared.Session;
            pendingCloses.AddRange(prepared.ConnectionsToClose);
            Exception? cleanupActionFailure = null;
            bool cleaned;
            try
            {
                cleaned = await CleanupExpiredAsync(execution, session,
                    cause => cleanupActionFailure = cause, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error)
            {
                expiredItemCleanupRejected = ReferenceEquals(cleanupActionFailure, error)
                    && execution.Request!.HasOnlyFailure(error)
                    && error is not OperationCanceledException
                    && !TransactionOutcomeUncertainException.Contains(error);
                if (expiredItemCleanupRejected)
                    throw new InvalidOperationException("Expired-item cleanup failed.", error);
                throw;
            }
            if (!cleaned)
            {
                expiredItemCleanupRejected = true;
                throw new InvalidOperationException(
                    "Selected character is no longer owned by the account during expired-item cleanup.");
            }
            await EnsurePuppetsAsync(execution, session, cancellationToken)
                .ConfigureAwait(false);
            await InitializeHousingAsync(execution, session, cancellationToken).ConfigureAwait(false);
            var state = await PrepareStateAsync(execution, session, prepared.Selected, prepared.Channel, cancellationToken)
                .ConfigureAwait(false);
            var entry = new SessionEntryState(context.Connection, accountId, message.RosterIndex, prepared.Channel,
                SendsFramesAfterTheCompletionMarker);
            entry.Select(session, prepared.Selected);
            await ExecuteAcceptedWorkflowAsync(execution, entry, state, refreshRoster, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (ChannelAdmissionRefusedException refusal)
        {
            try
            {
                await outbox.RegisterExplicitAsync(
                    context.Connection.ConnectionId,
                    new GameExplicitMessageDelivery(
                        [
                            new EntryAdmissionRejectedCommandMessage(refusal.Refusal.ErrorCode),
                            new EntryAdmissionNoticeMessage(refusal.Refusal.Message),
                        ],
                        []),
                    cancellationToken).ConfigureAwait(false);
                failure = ExceptionDispatchInfo.Capture(refusal);
            }
            catch (Exception deliveryFailure)
            {
                failure = ExceptionDispatchInfo.Capture(deliveryFailure);
            }
        }
        catch (SelectCharacterPhaseFailure phaseFailure)
        {
            // Preparation has already delivered whatever its departures announced.
            pendingCloses.AddRange(phaseFailure.ConnectionsToClose);
            failure = phaseFailure.Failure;
        }
        catch (Exception error)
        {
            failure = ExceptionDispatchInfo.Capture(error);
            if (expiredItemCleanupRejected)
            {
                try
                {
                    await outbox.RegisterExplicitAsync(
                        context.Connection.ConnectionId,
                        new GameExplicitMessageDelivery(
                            [new EntryAdmissionRejectedCommandMessage(0x02),
                                new EntryAdmissionNoticeMessage("Character entry failed. Please log in again.")],
                            []),
                        CancellationToken.None).ConfigureAwait(false);
                }
                catch
                {
                    // Entry failure and selected-session compensation remain primary.
                }
            }
            if (session is not null)
            {
                pendingCloses.Add(session.ConnectionId);
                try
                {
                    await CompensateAsync(execution, session, CancellationToken.None).ConfigureAwait(false);
                }
                catch
                {
                    // The workflow failure remains primary. A failed departure has delivered what did settle, and
                    // the compensation guarantees exact directory removal in its finally block.
                }
            }
        }

        if (failure is not null)
            logger.LogWarning("Character selection failed account={AccountId} roster={RosterIndex} connection={ConnectionId} cause={Cause}",
                accountId, message.RosterIndex, context.Connection.ConnectionId, failure.SourceException.GetType().Name);

        // After the workflow and its compensation have finished: closing runs the connection's own cleanup.
        foreach (var connectionId in pendingCloses.Distinct())
        {
            if (connectionId == context.Connection.ConnectionId)
                await closures.RequestCloseAsync(context.Connection, CancellationToken.None).ConfigureAwait(false);
            else
                await closures.ResolveAndRequestCloseAsync(connectionId, CancellationToken.None).ConfigureAwait(false);
        }

        failure?.Throw();
        return true;
    }

    private async ValueTask ExecuteAcceptedWorkflowAsync(
        CommandExecutionContext execution, SessionEntryState entry,
        SelectCharacterResult prepared, bool refreshRoster,
        CancellationToken cancellationToken)
    {
        var session = entry.Session;
        var friends = await ReadRelationsAsync(execution, session, cancellationToken).ConfigureAwait(false);
        var (record, team) = await ReadPvpEntryAsync(execution, session, cancellationToken).ConfigureAwait(false);
        var messages = WithPvpRecord(stateMessages.CreateValidated(prepared, friends), record, team);
        _ = BuildPrePublicationMessages(session, prepared, refreshRoster);
        ValidateSupplementalMessages(
            [new TrailingEquipmentLockSnapshotMessage(
                prepared.CharacterInventory, prepared.AccountInventory)]);

        foreach (var message in messages)
        {
            EnsureCurrent(session);
            await SendClassifiedAsync(session.ConnectionId, message, cancellationToken)
                .ConfigureAwait(false);
        }

        EnsureCurrent(session);

        // The refill runs, and its delta goes out, BEFORE the post-marker frames. The reference
        // session puts its one UPDATE_ITEM_LIST immediately after USER_POSITION -- the batch's own
        // last frame -- and only then sends the invisibility flags, the clone title, the roster
        // payload and the honour level. Running the command after them put our delta four frames
        // too late.
        var inventory = await DailyRefillAsync(execution, session, prepared, cancellationToken).ConfigureAwait(false);
        EnsureCurrent(session);
        prepared = inventory.Result;
        if (SendsFramesAfterTheCompletionMarker && inventory.CommittedUpdates.Count > 0)
        {
            await outbox.RegisterExplicitAsync(
                session.ConnectionId,
                new GameExplicitMessageDelivery(
                    GameInventoryDelivery.Notifications(inventory.CommittedUpdates),
                    []),
                cancellationToken).ConfigureAwait(false);
        }

        EnsureCurrent(session);
        if (SendsFramesAfterTheCompletionMarker)
        {
            // Built here, not before the refill: the refill replaces `prepared`, and a message set
            // composed from the older value would be stale by construction. None of these
            // frames reads anything the refill touches today, so this is not a fix -- it is the
            // difference between that being guaranteed and it being a coincidence. They are also
            // validated once above, before anything is sent, so a malformed set still fails before
            // the first frame goes out rather than halfway through.
            await outbox.RegisterExplicitAsync(
                session.ConnectionId,
                new GameExplicitMessageDelivery(
                    BuildPrePublicationMessages(session, prepared, refreshRoster),
                    []),
                cancellationToken).ConfigureAwait(false);
        }
        EnsureCurrent(session);

        entry.Prepare(prepared);
        entry.Publish(await PublishAsync(session, prepared, cancellationToken).ConfigureAwait(false));
        await coordinator.RunPostPublicationAsync(execution, entry, body, cancellationToken).ConfigureAwait(false);
    }

    private static IReadOnlyList<IGameServerMessage> BuildPrePublicationMessages(
            SelectedSessionIdentity session,
            SelectCharacterResult result, bool refreshRoster)
    {
        var messages = new List<SupplementalSynchronizationMessage>
        {
            new UserVisibilityMessage(
                session.WireUserId,
                result.CharacterEntry.Public.Display?.VisibilityBits ?? checked((byte)result.CharacterEntry.Public.VisibilityBits)),
            new CloneTitleStateMessage(result.CharacterEntry.Public.Display?.TitleAppearanceItemId ?? result.CharacterEntry.Public.CloneTitleItemId),
        };
        if (refreshRoster)
            messages.Add(new AccountRosterStateMessage(result.RosterEntry
                ?? throw new InvalidDataException("Roster state is unavailable.")));
        // Match the honor fields in the selected character's USERINFO snapshot.
        messages.Add(new HonorProgressStateMessage(
            result.CharacterEntry.Public.Honor.Level,
            result.CharacterEntry.Public.Honor.Experience));
        // NOTI 0x0025 GROWTH CAPSULE is not part of the A21 entry sequence. The reference sends
        // 0x0165, CMD 0x0239, the subtype-0x02 record and 0x0289 here and nothing else, and the
        // client overruns a stack buffer while reading this body -- a 66-thousand-element copy off
        // the end of its own stack -- so its A21 layout is not the one this encoder writes. The
        // encoder and its mirror stay; only the unsolicited entry-time send is withdrawn until the
        // layout is derived from a capture that actually contains it.
        _ = result.CharacterEntry.Skills.ProtocolMirror
            ?? throw new InvalidDataException("Skill protocol mirror is unavailable.");
        ValidateSupplementalMessages(messages);
        // A21 builds the local town actor from the post-entry roster. The USERINFO at
        // the start of selection cannot restore the actor's mood before that actor exists.
        if (refreshRoster && !result.World.Channel.Spawn.IsTransient
            && result.CharacterEntry.Public.Condition.MoodValue != 0)
            return [.. messages, .. CharacterUserStateProjection.Compose(result, publicOnly: true)];
        return messages;
    }

    private static void ValidateSupplementalMessages(
        IEnumerable<SupplementalSynchronizationMessage> messages)
    {
        foreach (var message in messages)
            _ = message.EncodePayloads();
    }

    private ValueTask SendClassifiedAsync(
        NetworkConnectionId connectionId,
        IGameServerMessage message,
        CancellationToken cancellationToken) =>
        message switch
        {
            IGameCmdMessage command =>
                outbox.RegisterCmdAsync(connectionId, command, cancellationToken),
            IGameNotiMessage notification =>
                outbox.RegisterNotiAsync(connectionId, notification, cancellationToken),
            _ => throw new InvalidDataException(
                $"Game message '{message.GetType().Name}' has no CMD/NOTI classification."),
        };

    private void EnsureCurrent(SelectedSessionIdentity session)
    {
        if (!selectedSessions.IsSelected(session))
        {
            throw new InvalidOperationException("Selected session is no longer current.");
        }
    }


    // Preparation runs in three steps so that a replaced session's departure is never part of the new session's
    // transaction: whatever that departure committed stays committed when the selection fails afterwards, and its
    // notifications are registered before anything of the new session is.
    internal async ValueTask<PreparedSelectedCharacterSession> PrepareSessionAsync(CommandExecutionContext execution,
        AccountId accountId, ushort rosterIndex, ChannelEntryIdentity channel,
        NetworkConnectionId connectionId, long generation, CancellationToken cancellationToken)
    {
        var selected = await units.ReadOnlyAsync(execution, new("PreflightSelectedCharacterSession", []), token =>
            PreflightSessionAsync(accountId, rosterIndex, channel, connectionId, generation, token), cancellationToken)
            .ConfigureAwait(false);
        var previous = selectedSessions.Find(accountId);
        NetworkConnectionId[] displaced = previous is not null && previous.ConnectionId != connectionId
            ? [previous.ConnectionId]
            : [];
        if (previous is not null)
            await DepartPreviousSessionAsync(execution, previous, connectionId, cancellationToken).ConfigureAwait(false);
        var session = await SelectSessionAsync(execution, accountId, selected, channel, connectionId, generation,
            previous, displaced, cancellationToken).ConfigureAwait(false);
        return new PreparedSelectedCharacterSession(session, selected, channel, displaced);
    }

    // Everything that can refuse the selection is asked here, before any previous session is touched: a refused
    // selection leaves the account's current session exactly as it was.
    private async ValueTask<ActiveCharacterState> PreflightSessionAsync(AccountId accountId, ushort rosterIndex,
        ChannelEntryIdentity channel, NetworkConnectionId connectionId, long generation, CancellationToken cancellationToken)
    {
        if (!users.TryGetByConnection(connectionId, out var online)
            || online?.AccountId != accountId || online.Generation != generation)
            throw new InvalidOperationException("Select-character connection generation is stale.");
        var selected = await preparation.PreflightAsync(
            accountId, rosterIndex, channel, cancellationToken)
            .ConfigureAwait(false);

        // This must precede every lifecycle side effect. A selected character that cannot be
        // represented by the game protocol is not an accepted session.
        _ = SelectedSessionIdentity.ToWireUserId(selected.Identity.CharacterId);
        return selected;
    }

    // The previous session leaves outside every unit, so each of its durable steps commits on its own. Only a switch
    // on the owner's own connection tells the owner. A displaced connection is closed whatever its departure did; when
    // the departure fails, this connection is closed too, because no selection follows an unfinished departure.
    private async ValueTask DepartPreviousSessionAsync(CommandExecutionContext execution, SelectedSessionIdentity previous,
        NetworkConnectionId connectionId, CancellationToken cancellationToken)
    {
        var sameConnection = previous.ConnectionId == connectionId;
        NetworkConnectionId[] closedOnFailure = sameConnection ? [connectionId] : [previous.ConnectionId, connectionId];
        try
        {
            try
            {
                // A failed departure has still delivered what did settle; a failed delivery fails it the same way.
                await departure.DepartAsync(execution, previous, notifyOwner: sameConnection, cancellationToken)
                    .ConfigureAwait(false);
            }
            finally
            {
                // A displaced session never stays selected beside its replacement, even when its departure failed.
                if (!sameConnection) _ = selectedSessions.ReleaseExact(previous);
            }
        }
        catch (Exception error)
        {
            if (sameConnection) _ = selectedSessions.ReleaseExact(previous);
            throw SelectCharacterPhaseFailure.Create(error, closedOnFailure);
        }
    }

    // The new session is selected in the unit named for the whole preparation. When that unit fails, the session is
    // cleaned and released only after the unit has rolled back, and this connection is closed with any displaced one.
    private async ValueTask<SelectedSessionIdentity> SelectSessionAsync(CommandExecutionContext execution,
        AccountId accountId, ActiveCharacterState selected, ChannelEntryIdentity channel, NetworkConnectionId connectionId,
        long generation, SelectedSessionIdentity? previous, IReadOnlyList<NetworkConnectionId> displaced,
        CancellationToken cancellationToken)
    {
        SelectedSessionIdentity? session = null;
        try
        {
            return await units.WriteAsync(execution, new("PrepareSelectedCharacterSession", []), (_, _) =>
            {
                if (!users.TryGetByConnection(connectionId, out var refreshed)
                    || refreshed?.AccountId != accountId
                    || (previous?.ConnectionId != connectionId
                        && refreshed.Generation != generation))
                {
                    throw new InvalidOperationException(
                        "Select-character connection changed during cleanup.");
                }

                session = SelectedSessionIdentity.Create(
                    accountId,
                    selected.Identity.CharacterId,
                    connectionId,
                    refreshed.Generation,
                    channel.ListenerPort);
                // The previous session has already left, so whatever it held cannot be mistaken for this one's.
                if (selectedSessions.Select(session) is not null)
                    throw new InvalidOperationException(
                        "A selected session changed during account selection.");
                return ValueTask.FromResult(session);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            // The connection changed before a session was made: there is nothing of this selection to release, and
            // this connection stays open as it always has; a displaced connection is still closed.
            if (session is null)
            {
                if (displaced.Count == 0) throw;
                throw SelectCharacterPhaseFailure.Create(error, displaced);
            }

            try
            {
                await departure.DepartAsync(execution, session, notifyOwner: true, CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch
            {
                // Preparation failure remains primary; a failed departure has still delivered what did settle.
                // Exact removal below is the minimum compensation whatever the departure reported.
            }
            finally
            {
                _ = selectedSessions.ReleaseExact(session);
            }

            throw SelectCharacterPhaseFailure.Create(error, [.. displaced, session.ConnectionId]);
        }
    }
    internal ValueTask<bool> CleanupExpiredAsync(CommandExecutionContext execution, SelectedSessionIdentity session,
        Action<Exception> failed, CancellationToken ct) => units.WriteAsync(execution, new("CleanupExpiredCharacterItems", []), async (_, token) =>
        {
            try { return (await expiredItems.CleanupAsync(session.AccountId, session.CharacterId, token).ConfigureAwait(false)).Owned; }
            catch (Exception error) { failed(error); throw; }
        }, ct);
    private ValueTask<bool> EnsurePuppetsAsync(CommandExecutionContext execution, SelectedSessionIdentity session, CancellationToken ct) =>
        units.WriteAsync(execution, new("EnsureDailyContractPuppets", []), (_, token) =>
        {
            if (!selectedSessions.IsSelected(session))
                throw new InvalidOperationException("Selected session changed before puppet delivery.");
            return puppets.EnsureDailyAsync(session.AccountId, session.CharacterId, token);
        }, ct);
    private ValueTask<bool> InitializeHousingAsync(CommandExecutionContext execution, SelectedSessionIdentity session, CancellationToken ct) =>
        units.WriteAsync(execution, new("InitializeHousing", []), async (_, token) =>
        {
            return await InitializeHousingStageAsync(selectedSessions, housingEntry, session, token).ConfigureAwait(false);
        }, ct);
    internal static async ValueTask<bool> InitializeHousingStageAsync(ISelectedSessionDomainService sessions,
        IMarriageHousingDomainService housing, SelectedSessionIdentity session, CancellationToken ct)
    {
        if (!sessions.IsSelected(session)) return false;
        await housing.InitializeAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false);
        return true;
    }
    internal ValueTask<SelectCharacterResult> PrepareStateAsync(CommandExecutionContext execution, SelectedSessionIdentity session,
        ActiveCharacterState selected, ChannelEntryIdentity channel, CancellationToken ct) =>
        units.WriteAsync(execution, new("PrepareSelectedCharacterState", []), async (_, token) =>
        {
            var result = await preparation.PrepareAsync(selected, session.AccountId, channel, token).ConfigureAwait(false);
            result = await preparation.PlaceAtSpawnAsync(session, result, token).ConfigureAwait(false);
            return await inventoryEntry.PrepareLeaseAsync(session, result, token).ConfigureAwait(false);
        }, ct);
    internal ValueTask<EntryInventoryPreparation> DailyRefillAsync(CommandExecutionContext execution, SelectedSessionIdentity session,
        SelectCharacterResult prepared, CancellationToken ct) => units.WriteAsync(execution, new("ApplySelectedCharacterDailyRefill", []),
            (_, token) => inventoryEntry.ApplyDailyRefillAsync(session, prepared, token), ct);
    internal async ValueTask<PublishedSelectedCharacterSession> PublishAsync(SelectedSessionIdentity session,
        SelectCharacterResult prepared, CancellationToken ct)
    {
        selectedSessions.EnterWorld(session);
        sessionEntry.Publish(session, prepared);
        return new(await sessionEntry.PlanTownPublicationAsync(session, prepared, ct).ConfigureAwait(false),
            await sessionEntry.PlanPvpAsync(session, prepared, ct).ConfigureAwait(false));
    }
    internal async ValueTask CompensateAsync(CommandExecutionContext execution,
        SelectedSessionIdentity session, CancellationToken ct)
    {
        try { await departure.DepartAsync(execution, session, notifyOwner: true, ct).ConfigureAwait(false); }
        finally { selectedSessions.ReleaseExact(session); }
    }
    /// <summary>The selected character's record and the account's current total-match team projection.</summary>
    private ValueTask<(PvpRecordView Record, PvpTotalMatchTeamView? Team)> ReadPvpEntryAsync(CommandExecutionContext execution,
        SelectedSessionIdentity session, CancellationToken ct) =>
        units.ReadOnlyAsync(execution, new("ReadSelectedCharacterPvpRecord", []),
            async token =>
            {
                var record = await pvpRecords.ViewAsync(session.CharacterId, token).ConfigureAwait(false);
                var team = await pvpTotalMatchTeams.ReadAsync(session.AccountId, token).ConfigureAwait(false);
                return (record, team);
            }, ct);

    /// <summary>
    /// NOTI <c>0x0030</c> right after HOTKEY_OPTION, as upstream <c>NewCharacterInitSequence</c> places it (after both
    /// USERINFO0 and the hotkeys): without it the client's grade bar reads 0/0. Every channel gets it, a duel lobby or not.
    /// </summary>
    internal static IReadOnlyList<IGameServerMessage> WithPvpRecord(
        IReadOnlyList<IGameServerMessage> messages, PvpRecordView record, PvpTotalMatchTeamView? team = null)
    {
        // A batch without the hotkeys (only a test's factory makes one) carries the record last.
        var after = messages.Count;
        for (var index = 0; index < messages.Count; index++)
            if (messages[index] is HotkeyStateMessage) after = index + 1;
        return team is null
            ? [.. messages.Take(after), new PvpBattle.PvpRecordMessage(record), .. messages.Skip(after)]
            : [.. messages.Take(after), new PvpBattle.PvpRecordMessage(record), new PvpTotalMatchTeamInfo(team), .. messages.Skip(after)];
    }

    // The entry batch carries the real friend list and the blacklist behind it (RQ-038). Read here,
    // after preparation committed and before the batch is composed, in a read-only unit of its own:
    // every friend's channel is where that friend is at this moment.
    private async ValueTask<FriendListRefresh> ReadRelationsAsync(CommandExecutionContext execution,
        SelectedSessionIdentity session, CancellationToken ct)
    {
        var refresh = await units.ReadOnlyAsync(execution, new("ReadSelectedCharacterRelations", []),
            token => FriendListRefresh.BuildAsync(session.CharacterId, relations, identities, selectedSessions, channels,
                clock.LocalTimeZone, token), ct).ConfigureAwait(false);
        foreach (var skipped in refresh.SkippedFriends)
            logger.LogWarning("Friend entry left out of entry character={CharacterId} target={Target}: NOTI 0x0111 cannot carry it ({NameBytes}-byte name, level {Level}, grow {Grow}, or a repeated name)",
                session.CharacterId.Value, skipped.Character.Value, skipped.Name.Length, skipped.Level, skipped.GrowType);
        foreach (var skipped in refresh.SkippedBlacklist)
            logger.LogWarning("Blacklist entry left out of entry character={CharacterId} target={Target}: its {NameBytes}-byte name does not fit CMD 0x0078",
                session.CharacterId.Value, skipped.Character.Value, skipped.Name.Length);
        return refresh;
    }
}
