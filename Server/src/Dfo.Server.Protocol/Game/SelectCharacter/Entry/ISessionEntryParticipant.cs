using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.SelectCharacter.Entry;

/// <summary>One piece of work a protocol slice does when a character is selected.</summary>
/// <remarks>
/// A stateless singleton: everything one entry needs travels in <see cref="ISessionEntryContext"/>. It never sees a
/// transaction, a work unit, an outbox or the projections: <see cref="SessionEntryCoordinator"/> opens and settles
/// the boundary its slot declares and registers what it hands over. A character entering again runs it again, so
/// running it twice must leave what running it once does.
/// </remarks>
internal interface ISessionEntryParticipant
{
    /// <summary>Where this participant runs; it must be one of <see cref="SessionEntrySlots.Ordered"/>.</summary>
    SessionEntrySlot Slot { get; }

    ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken);
}

/// <summary>A next step a write or steps slot's participant hands over through <see cref="ISessionEntryContext.Then"/>.</summary>
/// <remarks>
/// Runs after the step that handed it over has committed, in a write transaction of its own under the same slot
/// and protection, named <see cref="UnitName"/>. Held to the same rules as a participant.
/// </remarks>
internal interface ISessionEntryStep
{
    /// <summary>The work unit this step runs in, such as an online ticket refill's registered unit name.</summary>
    string UnitName { get; }

    ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken);
}

/// <summary>What a participant is given for one entry: the entry so far, and where its frames and changes go.</summary>
/// <remarks>
/// Deliberately without any transaction or work unit. A member that belongs to another stage or another kind of
/// slot throws <see cref="InvalidOperationException"/>, and so does every member once the participant has returned:
/// a continuation it left running cannot hand over anything late.
/// </remarks>
internal interface ISessionEntryContext
{
    /// <summary>The connection that asked for the selection.</summary>
    NetworkConnectionContext Connection { get; }

    AccountId Account { get; }

    /// <summary>The roster index the selection asked for.</summary>
    ushort RosterIndex { get; }

    ChannelEntryIdentity Channel { get; }

    /// <summary>The selected session; from the pre-publication stage on.</summary>
    SelectedSessionIdentity Session { get; }

    /// <summary>Whether the frames after the entry completion marker are sent at all.</summary>
    /// <remarks>When they are not, the domain work still runs; only the frames are left out.</remarks>
    bool SendsTrailingFrames { get; }

    /// <summary>The selected character before the snapshot is read; only before the snapshot.</summary>
    ActiveCharacterState Character { get; }

    /// <summary>The entry snapshot; from the snapshot on, including what earlier slots replaced.</summary>
    SelectCharacterResult Snapshot { get; }

    /// <summary>What publication planned for the town and the duel lobby; only after publication.</summary>
    PublishedSelectedCharacterSession Publication { get; }

    /// <summary>Frames for this session's connection and notices for others.</summary>
    ISessionEntryFrames Frames { get; }

    /// <summary>
    /// The outbox for the duel lobby projections, in the slot that declares this capability.
    /// </summary>
    /// <remarks>Registers at once, like <see cref="Frames"/> there, and refuses anything once the participant returned.</remarks>
    IGameCommandOutbox Outbox { get; }

    /// <summary>The projections for the town arrival and its exact-recipient retry, in the slot that declares this capability.</summary>
    ICommandProjections Projections { get; }

    /// <summary>Replaces the character the snapshot will be read from; only before the snapshot.</summary>
    void ReplaceCharacter(ActiveCharacterState character);

    /// <summary>Replaces the entry snapshot for every later slot; from the snapshot on, except where only steps are handed over.</summary>
    /// <remarks>In a write slot the replacement takes effect only if the participant's transaction commits.</remarks>
    void Replace(SelectCharacterResult snapshot);

    /// <summary>Leaves the roster out of this selection's frames; only at admission.</summary>
    void SkipRosterRefresh();

    /// <summary>Throws unless the selection request is still the current one.</summary>
    void DemandCurrent();

    /// <summary>
    /// Refuses the selection: the pre-publication transaction rolls back as a whole, and the entry ends with
    /// <see cref="SessionEntryRefusedException"/> once this participant has returned. Only before publication.
    /// </summary>
    void Refuse(SessionEntryRefusal refusal);

    /// <summary>
    /// Gives up this participant's work: its transaction rolls back, the failure is logged, its frames are dropped
    /// and the entry continues. Only in a slot that tolerates failures.
    /// </summary>
    void Decline(Exception cause);

    /// <summary>
    /// Hands over a next step, run after this one commits; only in a write slot, or in a steps slot, where the
    /// participant hands over nothing else.
    /// </summary>
    void Then(ISessionEntryStep next);
}

/// <summary>Where a participant hands over frames: its own connection's, and notices for others.</summary>
/// <remarks>
/// In the pre-publication stage and in a write slot nothing is registered here: the calls are kept in order and
/// registered once the transaction has committed, in slot order, and dropped with a rollback. In a slot without a
/// transaction each call registers at once, so other people's frames follow the order participants complete in.
/// </remarks>
internal interface ISessionEntryFrames
{
    /// <summary>Registers a frame for this session's connection, as CMD or NOTI by its own classification.</summary>
    ValueTask RegisterAsync(IGameServerMessage message, CancellationToken cancellationToken);

    /// <summary>Registers an explicit delivery whose required frames go to this session's connection.</summary>
    ValueTask RegisterExplicitAsync(GameExplicitMessageDelivery delivery, CancellationToken cancellationToken);

    /// <summary>Hands over a notification for <paramref name="audience"/>, projected like any other.</summary>
    ValueTask NotifyAsync<TNotification>(NotificationAudience audience, TNotification notification,
        CancellationToken cancellationToken)
        where TNotification : class, INotification<TNotification>;
}

/// <summary>The entry body's frames, which the coordinator places at the slots it owns.</summary>
/// <remarks>
/// The projection of the fixed snapshot in A21 order, cut into the segments between which feature frames sit. It
/// decides itself which of its segments go out when trailing frames are not sent.
/// </remarks>
internal interface ISessionEntryBody
{
    /// <summary>Hands over the body segment for <paramref name="slot"/>, an entry body slot.</summary>
    ValueTask WriteAsync(SessionEntrySlot slot, SessionEntryState entry, ISessionEntryFrames frames,
        CancellationToken cancellationToken);
}

/// <summary>A business refusal of the selection, answered with the entry rejection pair.</summary>
/// <param name="ErrorCode">The rejection command's error code.</param>
/// <param name="Message">The notice text shown to the player.</param>
/// <param name="Cause">What made the participant refuse, when something failed.</param>
internal sealed record SessionEntryRefusal(byte ErrorCode, string Message, Exception? Cause = null)
{
    /// <summary>The rejection command and its notice, in that order.</summary>
    public IReadOnlyList<IGameServerMessage> Frames =>
        [new EntryAdmissionRejectedCommandMessage(ErrorCode), new EntryAdmissionNoticeMessage(Message)];
}

/// <summary>A participant refused the selection; the pre-publication transaction has rolled back.</summary>
internal sealed class SessionEntryRefusedException(SessionEntryRefusal refusal)
    : Exception("A session entry participant refused the selection.", refusal.Cause)
{
    public SessionEntryRefusal Refusal { get; } = refusal;
}
