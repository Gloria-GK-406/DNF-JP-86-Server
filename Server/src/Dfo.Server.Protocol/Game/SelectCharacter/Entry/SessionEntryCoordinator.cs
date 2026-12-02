using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.SelectCharacter.Entry;

/// <summary>
/// Enters the character a selection asks for: the fixed steps, and between them the participants stage by stage, in
/// the order of <see cref="SessionEntrySlots.Ordered"/>.
/// </summary>
/// <remarks>
/// The coordinator owns every fixed step, every boundary and every registration; participants own neither. The
/// fixed steps are authentication and the channel, admission, the read-only preflight, the
/// previous session's departure, selecting the new session, the pre-publication stage, publication, the
/// post-publication stage and the closes (<see cref="EnterAsync"/>).
/// <list type="bullet">
/// <item>Before publication, every participant shares one write transaction with the snapshot read and the body;
/// what they hand over is kept and registered after the commit, in slot order, and dropped with a rollback.</item>
/// <item>After publication, a write slot's participant runs in a transaction of its own, and its frames, notices and
/// next steps follow its commit. A steps slot's participant runs without one and only hands over next steps, each in a
/// transaction of its own. A slot without a transaction registers at once, so other people's frames follow the
/// order participants complete in.</item>
/// <item>A failure ends the entry where it happened: the participants after it do not run. Only a tolerant slot's
/// participant fails alone, rolled back, logged and without its frames.</item>
/// <item>Once the new session is selected, earlier commits survive a failure. The frames registered
/// before it are delivered, the connection is closed and the failure is thrown. The
/// connection's disconnect departs the session as it stands, as it would any session whose connection is gone.</item>
/// </list>
/// Every participant call is fenced (<see cref="IParticipantTransactionFence"/>), so a participant cannot open a
/// boundary the coordinator does not know of. The coordinator knows no feature: a new entry step is a participant,
/// its registration and, only when it needs a new position, a slot.
/// </remarks>
internal sealed class SessionEntryCoordinator
{
    /// <summary>The unit name of the one pre-publication transaction.</summary>
    internal const string PrePublicationUnitName = "PrepareSelectedCharacterEntry";

    private readonly FrozenDictionary<SessionEntrySlot, ImmutableArray<ISessionEntryParticipant>> participants;
    private readonly ICommandWorkUnits units;
    private readonly IParticipantTransactionFence transactions;
    private readonly IOnlineUserQueryDomainService users;
    private readonly ISelectedSessionDomainService sessions;
    private readonly IGameCommandOutbox outbox;
    private readonly ICommandProjections projections;
    private readonly IChannelEntryDomainService channels;
    private readonly ICommandSessionDeparture departure;
    private readonly ICommandConnectionClosures closures;
    private readonly ISelectCharacterPreparationDomainService preparation;
    private readonly ISelectCharacterSessionEntryDomainService publication;
    private readonly ISessionEntryBody body;
    private readonly SelectCharacterDeliveryOptions delivery;
    private readonly ILogger<SessionEntryCoordinator> logger;

    public SessionEntryCoordinator(
        IEnumerable<ISessionEntryParticipant> participants,
        ICommandWorkUnits units,
        IParticipantTransactionFence transactions,
        IOnlineUserQueryDomainService users,
        ISelectedSessionDomainService sessions,
        IGameCommandOutbox outbox,
        ICommandProjections projections,
        IChannelEntryDomainService channels,
        ICommandSessionDeparture departure,
        ICommandConnectionClosures closures,
        ISelectCharacterPreparationDomainService preparation,
        ISelectCharacterSessionEntryDomainService publication,
        ISessionEntryBody body,
        SelectCharacterDeliveryOptions delivery,
        ILogger<SessionEntryCoordinator> logger)
    {
        var listed = participants.ToArray();
        foreach (var participant in listed)
        {
            if (SessionEntrySlots.OrderOf(participant.Slot) < 0)
                throw new InvalidOperationException(
                    $"Session entry participant '{participant.GetType().FullName}' names slot '{participant.Slot?.Name}', " +
                    $"which is not one of {nameof(SessionEntrySlots)}.{nameof(SessionEntrySlots.Ordered)}.");
            if (participant.Slot.Owner == SessionEntrySlotOwner.EntryBody)
                throw new InvalidOperationException(
                    $"Session entry participant '{participant.GetType().FullName}' names slot '{participant.Slot.Name}', " +
                    "where the coordinator places the entry body itself.");
        }

        // GroupBy keeps the registration order within a slot, though nothing may depend on it.
        this.participants = listed.GroupBy(participant => participant.Slot)
            .ToFrozenDictionary(group => group.Key, group => group.ToImmutableArray());
        this.units = units;
        this.transactions = transactions;
        this.users = users;
        this.sessions = sessions;
        this.outbox = outbox;
        this.projections = projections;
        this.channels = channels;
        this.departure = departure;
        this.closures = closures;
        this.preparation = preparation;
        this.publication = publication;
        this.body = body;
        this.delivery = delivery;
        this.logger = logger;
    }

    /// <summary>Enters the character <paramref name="request"/> selects on the connection it came from.</summary>
    /// <remarks>
    /// Authentication, the channel and admission fail as they are, with nothing closed. After them, every way out
    /// ends in the closes this entry decided on (<see cref="Closes"/>): the displaced connection, once preflight let
    /// the entry find one, always; this one whenever the entry fails in the previous session's departure or once a
    /// session has been made for it.
    /// </remarks>
    /// <exception cref="ChannelAdmissionRefusedException">The channel refused the character; it was told so.</exception>
    public async ValueTask EnterAsync(CommandExecutionContext execution, NetworkDispatchContext dispatch,
        SelectCharacterRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        ArgumentNullException.ThrowIfNull(dispatch);
        ArgumentNullException.ThrowIfNull(request);
        var connection = dispatch.Connection;
        if (!users.TryGetByConnection(connection.ConnectionId, out var online) || online?.AccountId is not { } account)
            throw new InvalidOperationException($"Game connection '{connection.ConnectionId}' is not authenticated.");
        var channel = await channels.ResolveAsync(connection.ListenerPort, cancellationToken).ConfigureAwait(false);
        var entry = new SessionEntryState(connection, account, request.RosterIndex, channel,
            delivery.SendsFramesAfterTheCompletionMarker);
        await RunAdmissionAsync(execution, entry, cancellationToken).ConfigureAwait(false);

        var closes = new Closes(connection);
        ExceptionDispatchInfo? failure = null;
        try
        {
            await SelectAsync(execution, entry, online.Generation, closes, cancellationToken).ConfigureAwait(false);
            // Everything from the expired items through the supplement frames is one transaction; its frames are
            // registered once it committed, in slot order.
            await RunPrePublicationAsync(execution, entry,
                (character, token) => preparation.ReadSnapshotAsync(character, account, channel, token), body,
                cancellationToken).ConfigureAwait(false);
            entry.Publish(await PublishAsync(entry.Session, entry.Snapshot, cancellationToken).ConfigureAwait(false));
            await RunPostPublicationAsync(execution, entry, body, cancellationToken).ConfigureAwait(false);
        }
        catch (ChannelAdmissionRefusedException refusal)
        {
            // Preflight refuses before anything of the account's current session is touched, so nothing is closed.
            try
            {
                await outbox.RegisterExplicitAsync(connection.ConnectionId,
                    new GameExplicitMessageDelivery(
                        new SessionEntryRefusal(refusal.Refusal.ErrorCode, refusal.Refusal.Message).Frames, []),
                    cancellationToken).ConfigureAwait(false);
                failure = ExceptionDispatchInfo.Capture(refusal);
            }
            catch (Exception deliveryFailure)
            {
                failure = ExceptionDispatchInfo.Capture(deliveryFailure);
            }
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
                    await outbox.RegisterExplicitAsync(connection.ConnectionId,
                        new GameExplicitMessageDelivery(rejection.Frames, []), CancellationToken.None).ConfigureAwait(false);
                }
                catch
                {
                    // The refusal remains the selection's failure, and the connection is closed all the same.
                }
            }

            // The selected session remains until its physical connection closes. Closing the
            // connection is what ends it: the disconnect departs it as it stands, and a refusal's frames go out first.
            if (entry.IsSelected) closes.Own();
        }

        if (failure is not null)
            logger.LogWarning("Character selection failed account={AccountId} roster={RosterIndex} connection={ConnectionId} cause={Cause}",
                account, request.RosterIndex, connection.ConnectionId, failure.SourceException.GetType().Name);

        // After the entry has finished, whichever way: closing runs each connection's own cleanup.
        await closes.CloseAsync(closures).ConfigureAwait(false);
        failure?.Throw();
    }

    // Selection runs in three steps so that a replaced session's departure is never part of the new session's
    // transaction: whatever that departure committed stays committed when the selection fails afterwards, and its
    // notifications are registered before anything of the new session is.
    private async ValueTask SelectAsync(CommandExecutionContext execution, SessionEntryState entry, long generation,
        Closes closes, CancellationToken cancellationToken)
    {
        var selected = await units.ReadOnlyAsync(execution, new("PreflightSelectedCharacterSession", []), token =>
            PreflightAsync(entry, generation, token), cancellationToken).ConfigureAwait(false);
        var connectionId = entry.Connection.ConnectionId;
        var previous = sessions.Find(entry.Account);
        if (previous is not null)
        {
            if (previous.ConnectionId != connectionId) closes.Displaced(previous.ConnectionId);
            await DepartPreviousAsync(execution, previous, connectionId, closes, cancellationToken).ConfigureAwait(false);
        }

        SelectedSessionIdentity? made = null;
        try
        {
            var session = await units.WriteAsync(execution, new("PrepareSelectedCharacterSession", []), (_, _) =>
            {
                if (!users.TryGetByConnection(connectionId, out var refreshed)
                    || refreshed?.AccountId != entry.Account
                    || (previous?.ConnectionId != connectionId && refreshed.Generation != generation))
                {
                    throw new InvalidOperationException("Select-character connection changed during cleanup.");
                }

                made = SelectedSessionIdentity.Create(entry.Account, selected.Identity.CharacterId, connectionId,
                    refreshed.Generation, entry.Channel.ListenerPort);
                // The previous session has already left, so whatever it held cannot be mistaken for this one's.
                if (sessions.Select(made) is not null)
                    throw new InvalidOperationException("A selected session changed during account selection.");
                return ValueTask.FromResult(made);
            }, cancellationToken).ConfigureAwait(false);
            entry.Select(session, selected);
        }
        catch when (made is not null)
        {
            // The session this unit made stays selected until the disconnect departs it.
            // When the connection changed before a session was made, there is nothing of this selection to end, and
            // this connection stays open as it always has.
            closes.Own();
            throw;
        }
    }

    // Everything that can refuse the selection is asked here, before any previous session is touched: a refused
    // selection leaves the account's current session exactly as it was.
    private async ValueTask<ActiveCharacterState> PreflightAsync(SessionEntryState entry, long generation,
        CancellationToken cancellationToken)
    {
        if (!users.TryGetByConnection(entry.Connection.ConnectionId, out var online)
            || online?.AccountId != entry.Account || online.Generation != generation)
            throw new InvalidOperationException("Select-character connection generation is stale.");
        var selected = await preparation.PreflightAsync(entry.Account, entry.RosterIndex, entry.Channel, cancellationToken)
            .ConfigureAwait(false);

        // This must precede every lifecycle side effect. A selected character that cannot be
        // represented by the game protocol is not an accepted session.
        _ = SelectedSessionIdentity.ToWireUserId(selected.Identity.CharacterId);
        return selected;
    }

    // The previous session leaves outside every unit, so each of its durable steps commits on its own. Only a switch
    // on the owner's own connection tells the owner. A displaced connection is closed whatever its departure did; when
    // the departure fails, this connection is closed too, because no selection follows an unfinished departure.
    private async ValueTask DepartPreviousAsync(CommandExecutionContext execution, SelectedSessionIdentity previous,
        NetworkConnectionId connectionId, Closes closes, CancellationToken cancellationToken)
    {
        var sameConnection = previous.ConnectionId == connectionId;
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
                if (!sameConnection) _ = sessions.ReleaseExact(previous);
            }
        }
        catch
        {
            if (sameConnection) _ = sessions.ReleaseExact(previous);
            closes.Own();
            throw;
        }
    }

    /// <summary>Publication, a fixed step: the session enters the world and the town and duel lobby plans are read.</summary>
    private async ValueTask<PublishedSelectedCharacterSession> PublishAsync(SelectedSessionIdentity session,
        SelectCharacterResult snapshot, CancellationToken cancellationToken)
    {
        sessions.EnterWorld(session);
        publication.Publish(session, snapshot);
        return new(await publication.PlanTownPublicationAsync(session, snapshot, cancellationToken).ConfigureAwait(false),
            await publication.PlanPvpAsync(session, snapshot, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Runs the admission participants, before anything of the selection changes.</summary>
    /// <remarks>Nothing is written and nothing is sent; an admission participant only shapes the selection.</remarks>
    public async ValueTask RunAdmissionAsync(CommandExecutionContext execution, SessionEntryState entry,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.IsSelected) throw new InvalidOperationException("Admission runs before the session is selected.");
        foreach (var slot in Slots(SessionEntryStage.Admission))
            foreach (var participant in ParticipantsOf(slot))
                await EnterAsync(participant.EnterAsync, new Context(this, execution, entry, slot, Mode.Admission, null),
                    entry, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs the participants before the snapshot, reads the snapshot, runs the participants and body segments after
    /// it, all in one write transaction, then registers everything they handed over in slot order.
    /// </summary>
    /// <param name="readSnapshot">The snapshot read, given the character as the participants before it left it.</param>
    /// <param name="body">The entry body, written at its slots from the snapshot as it stands there.</param>
    /// <exception cref="SessionEntryRefusedException">A participant refused; the transaction has rolled back.</exception>
    public async ValueTask RunPrePublicationAsync(CommandExecutionContext execution, SessionEntryState entry,
        Func<ActiveCharacterState, CancellationToken, ValueTask<SelectCharacterResult>> readSnapshot, ISessionEntryBody body,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(readSnapshot);
        ArgumentNullException.ThrowIfNull(body);
        var session = entry.Session;
        if (entry.HasSnapshot) throw new InvalidOperationException("The pre-publication stage has already run.");
        var kept = new KeptFrames(outbox, projections, session.ConnectionId);
        _ = await units.WriteAsync(execution, new(PrePublicationUnitName, []), async (_, token) =>
        {
            foreach (var slot in Slots(SessionEntryStage.BeforeSnapshot))
                await RunPrePublicationSlotAsync(execution, entry, slot, body, kept, token).ConfigureAwait(false);
            entry.Prepare(await readSnapshot(entry.Character, token).ConfigureAwait(false));
            foreach (var slot in Slots(SessionEntryStage.AfterSnapshot))
                await RunPrePublicationSlotAsync(execution, entry, slot, body, kept, token).ConfigureAwait(false);
            return true;
        }, cancellationToken).ConfigureAwait(false);

        EnsureCurrent(session);
        await kept.RegisterAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Runs every post-publication slot in order: participants in their boundaries, body segments at once.</summary>
    /// <remarks>
    /// Before each slot with work the session must still be the selected one. A failure outside a tolerant slot is
    /// thrown as it is, and no later participant runs.
    /// </remarks>
    public async ValueTask RunPostPublicationAsync(CommandExecutionContext execution, SessionEntryState entry,
        ISessionEntryBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(body);
        _ = entry.Publication;
        var session = entry.Session;
        foreach (var slot in Slots(SessionEntryStage.PostPublication))
        {
            if (slot.Owner == SessionEntrySlotOwner.EntryBody)
            {
                EnsureCurrent(session);
                await body.WriteAsync(slot, entry, new RegisteredFrames(outbox, projections, session.ConnectionId),
                    cancellationToken).ConfigureAwait(false);
                continue;
            }

            var listed = ParticipantsOf(slot);
            if (listed.Length == 0) continue;
            EnsureCurrent(session);
            foreach (var participant in listed)
            {
                switch (slot.Boundary)
                {
                    case SessionEntryBoundary.None:
                        var registered = new RegisteredFrames(outbox, projections, session.ConnectionId);
                        await EnterAsync(participant.EnterAsync, new Context(this, execution, entry, slot, Mode.Registered, registered),
                            entry, cancellationToken).ConfigureAwait(false);
                        break;
                    case SessionEntryBoundary.Write:
                        await WriteAsync(execution, entry, slot, participant.GetType().Name, slot.UnitName!, participant.EnterAsync,
                            cancellationToken).ConfigureAwait(false);
                        break;
                    case SessionEntryBoundary.Steps:
                        // Deciding which steps apply writes nothing, so it opens no unit; only the steps do.
                        var deciding = new Context(this, execution, entry, slot, Mode.Steps, null);
                        await EnterAsync(participant.EnterAsync, deciding, entry, cancellationToken).ConfigureAwait(false);
                        await RunNextAsync(execution, entry, slot, deciding.Next, cancellationToken).ConfigureAwait(false);
                        break;
                    default:
                        throw new InvalidOperationException($"Slot {slot.Name} declares an unknown boundary {slot.Boundary}.");
                }
            }
        }
    }

    private async ValueTask RunPrePublicationSlotAsync(CommandExecutionContext execution, SessionEntryState entry,
        SessionEntrySlot slot, ISessionEntryBody body, KeptFrames kept, CancellationToken cancellationToken)
    {
        if (slot.Owner == SessionEntrySlotOwner.EntryBody)
        {
            EnsureCurrent(entry.Session);
            await body.WriteAsync(slot, entry, kept, cancellationToken).ConfigureAwait(false);
            return;
        }

        var listed = ParticipantsOf(slot);
        if (listed.Length == 0) return;
        EnsureCurrent(entry.Session);
        foreach (var participant in listed)
        {
            var context = new Context(this, execution, entry, slot, Mode.PrePublication, kept);
            await EnterAsync(participant.EnterAsync, context, entry, cancellationToken).ConfigureAwait(false);
            if (context.Refusal is { } refusal) throw new SessionEntryRefusedException(refusal);
        }
    }

    /// <summary>
    /// One participant or next step in a write transaction of its own; then, once it committed, its frames and its
    /// next steps. False when a tolerant slot's step failed and was rolled back.
    /// </summary>
    private async ValueTask<bool> WriteAsync(CommandExecutionContext execution, SessionEntryState entry, SessionEntrySlot slot,
        string name, string unitName, Func<ISessionEntryContext, CancellationToken, ValueTask> enter,
        CancellationToken cancellationToken)
    {
        var kept = new KeptFrames(outbox, projections, entry.Session.ConnectionId);
        var context = new Context(this, execution, entry, slot, Mode.Write, kept);
        var declaration = new CommandWorkUnitDeclaration(unitName, Protection(execution, entry.Session, slot));
        if (slot.Tolerant)
        {
            Exception? declined = null;
            Exception? thrown = null;
            var written = await units.WriteResultAsync(execution, declaration, async (unit, token) =>
            {
                try
                {
                    await CallAsync(enter, context, token).ConfigureAwait(false);
                    declined = context.Declined;
                }
                catch (Exception error) when (error is not OperationCanceledException
                    && !TransactionOutcomeUncertainException.Contains(error)
                    && !ParticipantBoundaryException.Contains(error))
                {
                    thrown = error;
                }

                if ((thrown ?? declined) is { } cause) unit.RequireRollback(cause);
                return true;
            }, cancellationToken).ConfigureAwait(false);
            var failure = written is CommandWriteResult<bool>.CommitRolledBack rolledBack ? rolledBack.Cause : thrown ?? declined;
            if (failure is not null)
            {
                if (ParticipantBoundaryException.Contains(failure)) ExceptionDispatchInfo.Throw(failure);
                // A participant that declined has told the log why, in its own words; this only records that the entry
                // carried on. A failure it did not handle is told here, or nowhere. The comparison is by reference to
                // the object handed to RequireRollback above: a business rollback comes back as Returned, so failure is
                // that object itself, while CommitRolledBack carries only a failed commit's own cause, never it.
                logger.Log(ReferenceEquals(failure, declined) ? LogLevel.Debug : LogLevel.Warning, failure,
                    "Session entry participant {Participant} in slot {Slot} failed for character {Character}; its work was rolled back and the entry continues",
                    name, slot.Name, entry.Session.CharacterId.Value);
                return false;
            }
        }
        else
        {
            _ = await units.WriteAsync(execution, declaration, async (_, token) =>
            {
                await CallAsync(enter, context, token).ConfigureAwait(false);
                return true;
            }, cancellationToken).ConfigureAwait(false);
        }

        // As after the pre-publication commit: a session replaced while this step committed is not told of it.
        EnsureCurrent(entry.Session);
        context.Settle(entry);
        await kept.RegisterAsync(cancellationToken).ConfigureAwait(false);
        await RunNextAsync(execution, entry, slot, context.Next, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>The next steps a participant or step handed over, in order, each in a write transaction of its own.</summary>
    private async ValueTask RunNextAsync(CommandExecutionContext execution, SessionEntryState entry, SessionEntrySlot slot,
        IReadOnlyList<ISessionEntryStep> steps, CancellationToken cancellationToken)
    {
        foreach (var next in steps)
        {
            // A tolerant slot's failed step drops the steps after it; the entry still continues.
            if (!await WriteAsync(execution, entry, slot, next.GetType().Name, next.UnitName, next.EnterAsync, cancellationToken)
                    .ConfigureAwait(false))
                break;
        }
    }

    /// <summary>A participant outside a write slot's own transaction; what it changed applies once it returned.</summary>
    private async ValueTask EnterAsync(Func<ISessionEntryContext, CancellationToken, ValueTask> enter, Context context,
        SessionEntryState entry, CancellationToken cancellationToken)
    {
        await CallAsync(enter, context, cancellationToken).ConfigureAwait(false);
        if (context.Refusal is null) context.Settle(entry);
    }

    private async ValueTask CallAsync(Func<ISessionEntryContext, CancellationToken, ValueTask> enter, Context context,
        CancellationToken cancellationToken)
    {
        try
        {
            using (transactions.ForbidParticipantTransactions())
                await enter(context, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            context.Close();
        }
    }

    private IReadOnlyList<SelectedSessionRecipient> Protection(CommandExecutionContext execution,
        SelectedSessionIdentity session, SessionEntrySlot slot) => slot.Protection switch
        {
            SessionEntryProtection.None => [],
            SessionEntryProtection.Recipient => [Recipient(execution, session)],
            SessionEntryProtection.Session => [new(session, null)],
            _ => throw new InvalidOperationException($"Slot {slot.Name} declares an unknown protection {slot.Protection}."),
        };

    /// <summary>The exact session with its current physical connection and the selection request's frame metadata.</summary>
    private SelectedSessionRecipient Recipient(CommandExecutionContext execution, SelectedSessionIdentity session)
    {
        if (execution.Request is not CommandRequestContext.ProtocolNonEffect { Metadata: ProtocolFrameMetadata.Game frame })
            throw new InvalidOperationException("A recipient-protected entry slot needs the selection's protocol request.");
        var connection = users.TryGetByConnection(session.ConnectionId, out var user) ? user?.Connection : null;
        return new(session, connection, frame.Value);
    }

    private void EnsureCurrent(SelectedSessionIdentity session)
    {
        if (!sessions.IsSelected(session))
            throw new InvalidOperationException("Selected session is no longer current.");
    }

    private ImmutableArray<ISessionEntryParticipant> ParticipantsOf(SessionEntrySlot slot) =>
        participants.TryGetValue(slot, out var listed) ? listed : [];

    private static IEnumerable<SessionEntrySlot> Slots(SessionEntryStage stage) =>
        SessionEntrySlots.Ordered.Where(slot => slot.Stage == stage);

    /// <summary>The connections one entry closes once it has finished: the displaced one first, then its own.</summary>
    /// <remarks>
    /// Decided as the entry goes rather than carried by its failure, so each fixed step that knows a close is due
    /// says so where it knows it.
    /// </remarks>
    private sealed class Closes(NetworkConnectionContext own)
    {
        private NetworkConnectionId? displaced;
        private bool closesOwn;

        /// <summary>The previous session's other connection, closed however the entry ends.</summary>
        public void Displaced(NetworkConnectionId connection) => displaced = connection;

        /// <summary>This entry's own connection, closed because the entry failed past the point of leaving it open.</summary>
        public void Own() => closesOwn = true;

        public async ValueTask CloseAsync(ICommandConnectionClosures closures)
        {
            if (displaced is { } other)
                await closures.ResolveAndRequestCloseAsync(other, CancellationToken.None).ConfigureAwait(false);
            if (closesOwn)
                await closures.RequestCloseAsync(own, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private enum Mode
    {
        /// <summary>Before selection: no session, no frames.</summary>
        Admission,

        /// <summary>Inside the one pre-publication transaction; frames are kept until it commits.</summary>
        PrePublication,

        /// <summary>Inside a post-publication participant's own transaction; frames are kept until it commits.</summary>
        Write,

        /// <summary>After publication without a transaction; frames are registered at once.</summary>
        Registered,

        /// <summary>After publication without a transaction, only handing over next steps; no frames.</summary>
        Steps,
    }

    private sealed class Context(SessionEntryCoordinator coordinator, CommandExecutionContext execution,
        SessionEntryState entry, SessionEntrySlot slot, Mode mode, ISessionEntryFrames? frames) : ISessionEntryContext
    {
        private readonly List<ISessionEntryStep> next = [];
        private bool closed;
        private bool skipsRosterRefresh;
        private ActiveCharacterState? character;
        private SelectCharacterResult? snapshot;

        public SessionEntryRefusal? Refusal { get; private set; }

        public Exception? Declined { get; private set; }

        public IReadOnlyList<ISessionEntryStep> Next => next;

        public NetworkConnectionContext Connection => Open(entry.Connection);

        public AccountId Account => Open(entry.Account);

        public ushort RosterIndex => Open(entry.RosterIndex);

        public ChannelEntryIdentity Channel => Open(entry.Channel);

        public bool SendsTrailingFrames => Open(entry.SendsTrailingFrames);

        public SelectedSessionIdentity Session
        {
            get
            {
                Demand(nameof(Session), mode != Mode.Admission);
                return entry.Session;
            }
        }

        public ActiveCharacterState Character
        {
            get
            {
                Demand(nameof(Character), slot.Stage == SessionEntryStage.BeforeSnapshot);
                return character ?? entry.Character;
            }
        }

        public SelectCharacterResult Snapshot
        {
            get
            {
                Demand(nameof(Snapshot), slot.Stage >= SessionEntryStage.AfterSnapshot);
                return snapshot ?? entry.Snapshot;
            }
        }

        public PublishedSelectedCharacterSession Publication
        {
            get
            {
                Demand(nameof(Publication), slot.Stage == SessionEntryStage.PostPublication);
                return entry.Publication;
            }
        }

        public ISessionEntryFrames Frames
        {
            get
            {
                Demand(nameof(Frames), frames is not null);
                return new GuardedFrames(this, frames!);
            }
        }

        public IGameCommandOutbox Outbox
        {
            get
            {
                Demand(nameof(Outbox), mode == Mode.Registered && slot.ProjectionAccess == SessionEntryProjectionAccess.Outbox);
                return new GuardedOutbox(this, coordinator.outbox);
            }
        }

        public ICommandProjections Projections
        {
            get
            {
                Demand(nameof(Projections), mode == Mode.Registered && slot.ProjectionAccess == SessionEntryProjectionAccess.Projections);
                return new GuardedProjections(this, coordinator.projections);
            }
        }

        public void ReplaceCharacter(ActiveCharacterState replacement)
        {
            ArgumentNullException.ThrowIfNull(replacement);
            Demand(nameof(ReplaceCharacter), slot.Stage == SessionEntryStage.BeforeSnapshot);
            character = replacement;
        }

        public void Replace(SelectCharacterResult replacement)
        {
            ArgumentNullException.ThrowIfNull(replacement);
            Demand(nameof(Replace), slot.Stage >= SessionEntryStage.AfterSnapshot && mode != Mode.Steps);
            snapshot = replacement;
        }

        public void SkipRosterRefresh()
        {
            Demand(nameof(SkipRosterRefresh), mode == Mode.Admission);
            skipsRosterRefresh = true;
        }

        public void DemandCurrent()
        {
            DemandOpen();
            (execution.Request ?? throw new InvalidOperationException("The selection has no request.")).DemandCurrent();
        }

        public void Refuse(SessionEntryRefusal refusal)
        {
            ArgumentNullException.ThrowIfNull(refusal);
            Demand(nameof(Refuse), mode == Mode.PrePublication);
            Refusal ??= refusal;
        }

        public void Decline(Exception cause)
        {
            ArgumentNullException.ThrowIfNull(cause);
            Demand(nameof(Decline), mode == Mode.Write && slot.Tolerant);
            if (ParticipantBoundaryException.Contains(cause)) ExceptionDispatchInfo.Throw(cause);
            Declined ??= cause;
        }

        public void Then(ISessionEntryStep step)
        {
            ArgumentNullException.ThrowIfNull(step);
            Demand(nameof(Then), mode is Mode.Write or Mode.Steps);
            next.Add(step);
        }

        /// <summary>Ends what the participant can do; a continuation it left running is refused.</summary>
        public void Close() => closed = true;

        /// <summary>Applies what the participant changed, once its boundary has settled in its favour.</summary>
        public void Settle(SessionEntryState settled)
        {
            if (skipsRosterRefresh) settled.SkipRosterRefresh();
            if (character is not null) settled.ReplaceCharacter(character);
            if (snapshot is not null) settled.ReplaceSnapshot(snapshot);
        }

        public void DemandOpen()
        {
            if (closed)
                throw new ParticipantContextException(
                    $"The session entry participant in slot {slot.Name} has returned and can use its context no more.");
        }

        private T Open<T>(T value)
        {
            DemandOpen();
            return value;
        }

        private void Demand(string member, bool available)
        {
            DemandOpen();
            if (!available)
                throw new ParticipantContextException(
                    $"{member} is not available to a session entry participant in slot {slot.Name} " +
                    $"({slot.Stage}, {(mode == Mode.Write ? "own transaction" : mode.ToString())}{(slot.Tolerant ? ", tolerant" : string.Empty)}).");
        }
    }

    /// <summary>Registers a classified frame the way the selection always has: a CMD as a CMD, a NOTI as a NOTI.</summary>
    private static ValueTask RegisterClassifiedAsync(IGameCommandOutbox outbox, NetworkConnectionId connection,
        IGameServerMessage message, CancellationToken cancellationToken) => message switch
        {
            IGameCmdMessage command => outbox.RegisterCmdAsync(connection, command, cancellationToken),
            IGameNotiMessage notification => outbox.RegisterNotiAsync(connection, notification, cancellationToken),
            _ => throw Unclassified(message),
        };

    private static InvalidDataException Unclassified(IGameServerMessage message) =>
        new($"Game message '{message.GetType().Name}' has no CMD/NOTI classification.");

    /// <summary>Frames registered at once, for a slot without a transaction.</summary>
    private sealed class RegisteredFrames(IGameCommandOutbox outbox, ICommandProjections projections,
        NetworkConnectionId connection) : ISessionEntryFrames
    {
        public ValueTask RegisterAsync(IGameServerMessage message, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(message);
            return RegisterClassifiedAsync(outbox, connection, message, cancellationToken);
        }

        public ValueTask RegisterExplicitAsync(GameExplicitMessageDelivery delivery, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(delivery);
            return outbox.RegisterExplicitAsync(connection, delivery, cancellationToken);
        }

        public async ValueTask NotifyAsync<TNotification>(NotificationAudience audience, TNotification notification,
            CancellationToken cancellationToken) where TNotification : class, INotification<TNotification>
        {
            ArgumentNullException.ThrowIfNull(audience);
            ArgumentNullException.ThrowIfNull(notification);
            _ = await projections.ProjectAsync(audience, notification, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Frames kept in hand-over order and registered only after the transaction they belong to committed.</summary>
    /// <remarks>A frame without a CMD/NOTI class fails when it is handed over, inside the transaction, not after it.</remarks>
    private sealed class KeptFrames(IGameCommandOutbox outbox, ICommandProjections projections,
        NetworkConnectionId connection) : ISessionEntryFrames
    {
        private readonly List<Func<CancellationToken, ValueTask>> kept = [];

        public ValueTask RegisterAsync(IGameServerMessage message, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(message);
            if (message is not (IGameCmdMessage or IGameNotiMessage)) throw Unclassified(message);
            kept.Add(token => RegisterClassifiedAsync(outbox, connection, message, token));
            return ValueTask.CompletedTask;
        }

        public ValueTask RegisterExplicitAsync(GameExplicitMessageDelivery delivery, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(delivery);
            kept.Add(token => outbox.RegisterExplicitAsync(connection, delivery, token));
            return ValueTask.CompletedTask;
        }

        public ValueTask NotifyAsync<TNotification>(NotificationAudience audience, TNotification notification,
            CancellationToken cancellationToken) where TNotification : class, INotification<TNotification>
        {
            ArgumentNullException.ThrowIfNull(audience);
            ArgumentNullException.ThrowIfNull(notification);
            kept.Add(async token => _ = await projections.ProjectAsync(audience, notification, token).ConfigureAwait(false));
            return ValueTask.CompletedTask;
        }

        public async ValueTask RegisterAsync(CancellationToken cancellationToken)
        {
            foreach (var registration in kept)
                await registration(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>A participant's view of its frames, closed with the participant.</summary>
    private sealed class GuardedFrames(Context context, ISessionEntryFrames inner) : ISessionEntryFrames
    {
        public ValueTask RegisterAsync(IGameServerMessage message, CancellationToken cancellationToken)
        {
            context.DemandOpen();
            return inner.RegisterAsync(message, cancellationToken);
        }

        public ValueTask RegisterExplicitAsync(GameExplicitMessageDelivery delivery, CancellationToken cancellationToken)
        {
            context.DemandOpen();
            return inner.RegisterExplicitAsync(delivery, cancellationToken);
        }

        public ValueTask NotifyAsync<TNotification>(NotificationAudience audience, TNotification notification,
            CancellationToken cancellationToken) where TNotification : class, INotification<TNotification>
        {
            context.DemandOpen();
            return inner.NotifyAsync(audience, notification, cancellationToken);
        }
    }

    /// <summary>The outbox, handed to a participant without a transaction for as long as it runs.</summary>
    private sealed class GuardedOutbox(Context context, IGameCommandOutbox inner) : IGameCommandOutbox
    {
        public ValueTask<bool> RegisterCmdWithOutcomeAsync(NetworkConnectionId connectionId, IGameCmdMessage message,
            CancellationToken cancellationToken)
        {
            context.DemandOpen();
            return inner.RegisterCmdWithOutcomeAsync(connectionId, message, cancellationToken);
        }

        public ValueTask<bool> RegisterNotiWithOutcomeAsync(NetworkConnectionId connectionId, IGameNotiMessage message,
            CancellationToken cancellationToken)
        {
            context.DemandOpen();
            return inner.RegisterNotiWithOutcomeAsync(connectionId, message, cancellationToken);
        }

        public ValueTask RegisterCmdAsync(NetworkConnectionId connectionId, IGameCmdMessage message, CancellationToken cancellationToken)
        {
            context.DemandOpen();
            return inner.RegisterCmdAsync(connectionId, message, cancellationToken);
        }

        public ValueTask RegisterNotiAsync(NetworkConnectionId connectionId, IGameNotiMessage message, CancellationToken cancellationToken)
        {
            context.DemandOpen();
            return inner.RegisterNotiAsync(connectionId, message, cancellationToken);
        }

        public ValueTask RegisterBatchAsync(NetworkConnectionContext expectedConnection, IReadOnlyList<IGameServerMessage> messages,
            CancellationToken cancellationToken)
        {
            context.DemandOpen();
            return inner.RegisterBatchAsync(expectedConnection, messages, cancellationToken);
        }

        public ValueTask RegisterExplicitAsync(NetworkConnectionId requiredDirectConnectionId, GameExplicitMessageDelivery delivery,
            CancellationToken cancellationToken)
        {
            context.DemandOpen();
            return inner.RegisterExplicitAsync(requiredDirectConnectionId, delivery, cancellationToken);
        }

        public ValueTask RegisterBatchAsync(NetworkConnectionContext expectedConnection, IReadOnlyList<IGameServerMessage> messages,
            ICommandRegistrationAttempt attempt, CancellationToken cancellationToken)
        {
            context.DemandOpen();
            return inner.RegisterBatchAsync(expectedConnection, messages, attempt, cancellationToken);
        }

        public ValueTask RegisterExplicitAsync(NetworkConnectionId connectionId, GameExplicitMessageDelivery delivery,
            ICommandRegistrationAttempt attempt, CancellationToken cancellationToken)
        {
            context.DemandOpen();
            return inner.RegisterExplicitAsync(connectionId, delivery, attempt, cancellationToken);
        }
    }

    /// <summary>The projections, under the same terms as <see cref="GuardedOutbox"/>.</summary>
    private sealed class GuardedProjections(Context context, ICommandProjections inner) : ICommandProjections
    {
        public ValueTask<NotificationDelivery> ProjectAsync<TNotification>(NotificationAudience audience,
            TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : class, INotification<TNotification>
        {
            context.DemandOpen();
            return inner.ProjectAsync(audience, notification, cancellationToken);
        }
    }
}
