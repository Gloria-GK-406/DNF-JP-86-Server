using Dfo.Server.Data.Accounts;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Pvp;
using System.Runtime.ExceptionServices;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Networking;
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

    private readonly IOnlineUserQueryDomainService users;
    private readonly IChannelEntryDomainService channels;
    private readonly ISelectedSessionDomainService selectedSessions;
    private readonly IGameCommandOutbox outbox;
    private readonly ICommandConnectionClosures closures;
    private readonly ICommandSessionDeparture departure;
    private readonly ICommandWorkUnits units;
    private readonly ISelectCharacterPreparationDomainService preparation;
    private readonly ISelectCharacterSessionEntryDomainService sessionEntry;
    private readonly SelectCharacterDeliveryOptions delivery;
    private readonly IPvpTotalMatchRepresentativeSwitchDomainService representativeSwitch;
    private readonly SessionEntryCoordinator coordinator;
    private readonly ISessionEntryBody body;
    public GameSelectCharacterCommandHandler(IOnlineUserQueryDomainService users, IChannelEntryDomainService channels,
        ISelectedSessionDomainService selectedSessions,
        IGameCommandOutbox outbox, ICommandConnectionClosures closures,
        ICommandSessionDeparture departure, ICommandWorkUnits units, ISelectCharacterPreparationDomainService preparation,
        ISelectCharacterSessionEntryDomainService sessionEntry, ILogger<GameSelectCharacterCommandHandler> logger,
        SelectCharacterDeliveryOptions delivery,
        IPvpTotalMatchRepresentativeSwitchDomainService representativeSwitch,
        SessionEntryCoordinator coordinator, ISessionEntryBody body)
    {
        this.logger = logger;
        this.users=users; this.channels=channels; this.selectedSessions=selectedSessions;
        this.outbox=outbox; this.closures=closures; this.departure=departure; this.units=units; this.preparation=preparation;
        this.sessionEntry=sessionEntry; this.delivery=delivery;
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
        try
        {
            var prepared = await PrepareSessionAsync(execution, accountId, message.RosterIndex, channel,
                context.Connection.ConnectionId, onlineUser.Generation, cancellationToken).ConfigureAwait(false);
            session = prepared.Session;
            pendingCloses.AddRange(prepared.ConnectionsToClose);
            var entry = new SessionEntryState(context.Connection, accountId, message.RosterIndex, prepared.Channel,
                SendsFramesAfterTheCompletionMarker);
            entry.Select(session, prepared.Selected);
            if (!refreshRoster) entry.SkipRosterRefresh();
            // Everything from the expired items through the supplement frames is one transaction; its frames are
            // registered once it committed, in slot order.
            await coordinator.RunPrePublicationAsync(execution, entry,
                (character, token) => preparation.ReadSnapshotAsync(character, accountId, prepared.Channel, token),
                body, cancellationToken).ConfigureAwait(false);
            entry.Publish(await PublishAsync(session, entry.Snapshot, cancellationToken).ConfigureAwait(false));
            await coordinator.RunPostPublicationAsync(execution, entry, body, cancellationToken).ConfigureAwait(false);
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
            // A refusal is answered only when it is the request's one failure: a storage rollback that failed under
            // it is an infrastructure failure, not a refusal the player should be told of. What the selection fails
            // with is what made the participant refuse.
            var rejection = error is SessionEntryRefusedException refused && execution.Request!.HasOnlyFailure(refused)
                ? refused.Refusal : null;
            failure = ExceptionDispatchInfo.Capture(rejection?.Cause ?? error);
            if (rejection is not null)
            {
                try
                {
                    await outbox.RegisterExplicitAsync(
                        context.Connection.ConnectionId,
                        new GameExplicitMessageDelivery(rejection.Frames, []),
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
}
