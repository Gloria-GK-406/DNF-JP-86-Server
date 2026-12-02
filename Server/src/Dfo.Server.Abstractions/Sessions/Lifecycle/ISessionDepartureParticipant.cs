using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Sessions.Lifecycle;

/// <summary>What one domain does when an exact selected session leaves.</summary>
/// <remarks>
/// A departure runs in two phases. Every participant samples first, read only, before any of them changes
/// anything; then the coordinator runs the actions they returned, in the order of
/// <see cref="SessionDepartureSlots.Ordered"/>. A participant never sees a transaction, a work unit or an outbox:
/// the coordinator opens and settles the boundary its slot declares, and the participant's peers learn of the
/// departure only through the notices it hands over.
/// </remarks>
public interface ISessionDepartureParticipant
{
    /// <summary>Where this participant runs; it must be one of <see cref="SessionDepartureSlots.Ordered"/>.</summary>
    SessionDepartureSlot Slot { get; }

    /// <summary>Reads what the departure will change, or null when there is nothing to do for this session.</summary>
    /// <remarks>
    /// Changes nothing. A participant whose departure settles other exact sessions names them through
    /// <see cref="SessionDepartureCapture.Affects"/> here: the effect footprint is fixed once sampling ends.
    /// </remarks>
    ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken);
}

/// <summary>One step of a participant's departure, run inside the boundary its slot declares.</summary>
public interface ISessionDepartureAction
{
    ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken);

    /// <summary>
    /// Called after this step failed and its boundary was rolled back; true counts it as a departure failure.
    /// </summary>
    /// <remarks>
    /// What the failed step handed over is already gone: its notices and its next steps. What this method hands
    /// over through <paramref name="context"/> is kept and runs, whatever it returns. False means the participant
    /// has dealt with the failure itself, such as leaving a settlement to its deadline scheduler.
    /// </remarks>
    bool Failed(Exception error, ISessionDepartureContext context) => true;

    /// <summary>The exact sampled sessions affected by this action, when narrower than the participant's footprint.</summary>
    IReadOnlyCollection<SelectedSessionIdentity>? SettlementSessions => null;

    /// <summary>Removes this action's affected run from settlement after an uncertain transaction, without opening a transaction.</summary>
    void Quarantine() { }
}

/// <summary>What a departure step is given: the session, and where its notices and next steps go.</summary>
/// <remarks>Deliberately without any transaction, work unit or outbox.</remarks>
public interface ISessionDepartureContext
{
    SelectedSessionIdentity Session { get; }

    /// <summary>Whether the leaving session itself is told (a required owner notice), as opposed to only its peers.</summary>
    bool NotifiesOwner { get; }

    /// <summary>Holds effects to the exact sessions sampled as affected.</summary>
    IEffectFootprintRecorder Footprint { get; }

    /// <summary>Hands over a notice, delivered only if this step settles.</summary>
    void Notify(ISessionDepartureNotice notice);

    /// <summary>
    /// Registers this participant's next step, run after this one has settled, in a boundary of its own under the
    /// same slot.
    /// </summary>
    void Then(ISessionDepartureAction next);
}

/// <summary>What a participant samples with, and where it names the other exact sessions its departure settles.</summary>
public sealed class SessionDepartureCapture
{
    private readonly HashSet<SelectedSessionIdentity> affected;

    public SessionDepartureCapture(SelectedSessionIdentity session, bool notifiesOwner)
    {
        ArgumentNullException.ThrowIfNull(session);
        Session = session;
        NotifiesOwner = notifiesOwner;
        affected = [session];
    }

    public SelectedSessionIdentity Session { get; }

    public bool NotifiesOwner { get; }

    /// <summary>Every exact session the departure may record effects for; always includes <see cref="Session"/>.</summary>
    public IReadOnlySet<SelectedSessionIdentity> Affected => affected;

    /// <summary>Names another exact session this departure settles, such as a member a tower run leaves behind.</summary>
    public void Affects(SelectedSessionIdentity session)
    {
        ArgumentNullException.ThrowIfNull(session);
        affected.Add(session);
    }
}

/// <summary>A domain fact about a departure that somebody is to be told of.</summary>
/// <remarks>
/// Defined by the domain that hands it over and free of protocol types; the protocol slice that owns its frames
/// registers one projection for its type.
/// </remarks>
public interface ISessionDepartureNotice;

/// <summary>The one delivery of a departure's notices, in the protocol's segment order.</summary>
public interface ISessionDepartureNoticeDelivery
{
    /// <param name="notices">The notices of the steps that settled, in the order they were handed over.</param>
    ValueTask DeliverAsync(IReadOnlyList<ISessionDepartureNotice> notices, CancellationToken cancellationToken);
}
