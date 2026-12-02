using System.Collections.Frozen;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Sessions.Lifecycle;

/// <summary>A departure finished with one or more failed steps; what did settle has been delivered.</summary>
/// <remarks>
/// A failed step costs only its own effects and notices. Everything else still ran and was told, which is why a
/// departure reports its failures after its delivery rather than in place of it. A delivery that throws as well
/// is one more failure in the same aggregate; without step failures it propagates as it is.
/// </remarks>
public sealed class SessionDepartureFailure(
    IReadOnlyList<ISessionDepartureNotice> notices, IReadOnlyCollection<Exception> failures)
    : AggregateException("The selected session left with failed departure steps.", failures)
{
    /// <summary>The notices handed to the delivery, in the order the settled steps produced them.</summary>
    public IReadOnlyList<ISessionDepartureNotice> Notices { get; } = notices;
}

/// <summary>A departure in which every step settled.</summary>
public sealed record SessionDepartureResult(IReadOnlyList<ISessionDepartureNotice> Notices);

/// <summary>One participant's sampled action.</summary>
internal sealed record SessionDepartureStep(ISessionDepartureParticipant Participant, ISessionDepartureAction Action,
    IReadOnlySet<SelectedSessionIdentity> Affected);

/// <summary>What sampling found: the actions to run and the exact sessions the departure may settle.</summary>
/// <remarks>Runs once: a second departure of the same session samples again.</remarks>
internal sealed class SessionDeparturePlan(
    SelectedSessionIdentity session, bool notifiesOwner, FrozenSet<SelectedSessionIdentity> owners,
    IReadOnlyList<SessionDepartureStep> steps, IReadOnlyList<Exception> captureFailures)
{
    private int claimed;

    public SelectedSessionIdentity Session { get; } = session;

    public bool NotifiesOwner { get; } = notifiesOwner;

    /// <summary>The effect footprint's owners, fixed when sampling ended.</summary>
    public FrozenSet<SelectedSessionIdentity> Owners { get; } = owners;

    internal IReadOnlyList<SessionDepartureStep> Steps { get; } = steps;

    internal IReadOnlyList<Exception> CaptureFailures { get; } = captureFailures;

    internal void Claim()
    {
        if (Interlocked.Exchange(ref claimed, 1) != 0)
            throw new InvalidOperationException("This departure plan has already run.");
    }
}

/// <summary>Runs an exact selected session's departure: every participant, the fixed end, then the one delivery.</summary>
/// <remarks>
/// The coordinator owns the boundaries. A durable slot's step runs in a transaction the coordinator opens and
/// commits on its own, so a failure undoes that step and nothing else; a runtime slot's step runs in none.
/// Participants cannot open one themselves (<see cref="DomainTransactionScope.ForbidParticipantTransactions"/>),
/// and the departure refuses to run inside a caller's transaction, which it would otherwise have to join or
/// nest in. The caller's token reaches only the delivery: a departure abandoned halfway would leave exactly the
/// half-released session it exists to prevent.
/// </remarks>
internal sealed class SessionDepartureCoordinator
{
    private readonly ISessionDepartureParticipant[] participants;
    private readonly DomainTransactionScope transactions;
    private readonly ISelectedSessionDomainService sessions;
    private readonly IOnlineCharacterRuntimeDomainService runtime;
    private readonly ICharacterContainerDomainService containers;
    private readonly CharacterActivityStore activities;
    private readonly ISessionDepartureNoticeDelivery delivery;
    private readonly SelectedSessionSafety safety;
    // Successful departures consume the facts sampled by their owners. An uncertain departure
    // may leave those facts behind, even after an exact value copy is handed to a later job.
    private readonly Dictionary<SelectedSessionIdentity, HashSet<ISessionDepartureParticipant>> uncertain = [];
    private readonly ILogger<SessionDepartureCoordinator> logger;

    public SessionDepartureCoordinator(
        IEnumerable<ISessionDepartureParticipant> participants,
        DomainTransactionScope transactions,
        ISelectedSessionDomainService sessions,
        IOnlineCharacterRuntimeDomainService runtime,
        ICharacterContainerDomainService containers,
        CharacterActivityStore activities,
        ISessionDepartureNoticeDelivery delivery,
        SelectedSessionSafety safety,
        ILogger<SessionDepartureCoordinator> logger)
    {
        var listed = participants.ToArray();
        foreach (var participant in listed)
        {
            if (OrderOf(participant.Slot) < 0)
                throw new InvalidOperationException(
                    $"Session departure participant '{participant.GetType().FullName}' names slot '{participant.Slot?.Name}', " +
                    $"which is not one of {nameof(SessionDepartureSlots)}.{nameof(SessionDepartureSlots.Ordered)}.");
        }

        // OrderBy is stable: within a slot the registration order stands, though nothing may depend on it.
        this.participants = [.. listed.OrderBy(participant => OrderOf(participant.Slot))];
        this.transactions = transactions;
        this.sessions = sessions;
        this.runtime = runtime;
        this.containers = containers;
        this.activities = activities;
        this.delivery = delivery;
        this.safety = safety;
        this.logger = logger;
    }

    /// <summary>Samples every participant, read only, before anything changes.</summary>
    /// <remarks>A participant whose sampling throws counts as failed and runs nothing; the others still sample.</remarks>
    public async ValueTask<SessionDeparturePlan> CaptureAsync(SelectedSessionIdentity session, bool notifyOwner)
    {
        ArgumentNullException.ThrowIfNull(session);
        DemandNoOpenTransaction();
        uncertain.TryGetValue(session, out var terminal);
        var affected = new HashSet<SelectedSessionIdentity> { session };
        var steps = new List<SessionDepartureStep>();
        var failures = new List<Exception>();
        foreach (var participant in participants)
        {
            if (terminal?.Contains(participant) == true) continue;
            try
            {
                var capture = new SessionDepartureCapture(session, notifyOwner);
                ISessionDepartureAction? action;
                using (transactions.ForbidParticipantTransactions())
                    action = await participant.CaptureAsync(capture, CancellationToken.None).ConfigureAwait(false);
                if (action is not null)
                {
                    steps.Add(new(participant, action, capture.Affected));
                    affected.UnionWith(capture.Affected);
                }
            }
            catch (Exception error)
            {
                failures.Add(Counted(participant, error));
            }
        }

        return new(session, notifyOwner, affected.ToFrozenSet(), steps, failures);
    }

    /// <summary>Runs the sampled steps in slot order, ends the session, and delivers what settled.</summary>
    /// <exception cref="SessionDepartureFailure">Some step failed; the rest ran and their notices were delivered.</exception>
    public async ValueTask<SessionDepartureResult> DepartAsync(
        SessionDeparturePlan plan, IEffectFootprintRecorder footprint, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(footprint);
        DemandNoOpenTransaction();
        plan.Claim();
        var failures = new List<Exception>(plan.CaptureFailures);
        var notices = new List<ISessionDepartureNotice>();
        foreach (var step in plan.Steps)
        {
            if (uncertain.TryGetValue(plan.Session, out var terminal) && terminal.Contains(step.Participant))
                continue;
            await RunAsync(step, step.Action, plan, footprint, notices, failures).ConfigureAwait(false);
        }

        End(plan.Session, failures);

        try
        {
            await delivery.DeliverAsync(notices, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (failures.Count > 0)
        {
            failures.Add(error);
            throw new SessionDepartureFailure(notices, failures);
        }

        if (failures.Count > 0) throw new SessionDepartureFailure(notices, failures);
        return new(notices);
    }

    /// <summary>One step, then the next steps it registered, depth first.</summary>
    private async ValueTask RunAsync(SessionDepartureStep step, ISessionDepartureAction action,
        SessionDeparturePlan plan, IEffectFootprintRecorder footprint, List<ISessionDepartureNotice> notices, List<Exception> failures)
    {
        var participant = step.Participant;
        var durable = participant.Slot.Transaction == SessionDepartureTransaction.Durable;
        SelectedSessionRecipient[] recipients;
        try
        {
            var affected = action.SettlementSessions ?? step.Affected;
            if (affected.Any(session => !step.Affected.Contains(session)))
                throw new ParticipantContextException("A departure action cannot widen its participant's sampled sessions.");
            recipients = durable ? affected.Select(safety.CaptureForDeparture).ToArray() : [];
        }
        catch (Exception captureError)
        {
            failures.Add(Counted(participant, captureError));
            return;
        }

        var context = new StepContext(plan, footprint);
        var (completion, error) = await SettleAsync(participant, action, context).ConfigureAwait(false);
        context.Close();
        if (completion == DomainTransactionCompletion.Uncertain)
        {
            MarkUncertain(plan.Session, participant);
            await QuarantineAsync(action, recipients, participant, error!, failures).ConfigureAwait(false);
        }
        if (error is not null)
        {
            // What the failed step handed over went with its rollback; only what Failed hands over is kept.
            context = new StepContext(plan, footprint);
            bool counts;
            try
            {
                using (transactions.ForbidParticipantTransactions())
                    counts = action.Failed(error, context);
            }
            catch (Exception handling)
            {
                context.Close();
                if (completion != DomainTransactionCompletion.Uncertain) failures.Add(Counted(participant, error));
                failures.Add(Counted(participant, handling));
                return;
            }

            context.Close();
            if (completion != DomainTransactionCompletion.Uncertain && (counts || ParticipantBoundaryException.Contains(error)))
                failures.Add(Counted(participant, error));
        }

        notices.AddRange(context.Notices);
        foreach (var next in context.Next)
            await RunAsync(step, next, plan, footprint, notices, failures).ConfigureAwait(false);
    }

    private void MarkUncertain(SelectedSessionIdentity session, ISessionDepartureParticipant participant)
    {
        if (!uncertain.TryGetValue(session, out var terminal))
        {
            terminal = new(ReferenceEqualityComparer.Instance);
            uncertain.Add(session, terminal);
        }
        terminal.Add(participant);
    }

    private async ValueTask QuarantineAsync(ISessionDepartureAction action, SelectedSessionRecipient[] recipients,
        ISessionDepartureParticipant participant, Exception error, List<Exception> failures)
    {
        failures.Add(Counted(participant, error));
        try
        {
            using (transactions.ForbidParticipantTransactions())
                action.Quarantine();
        }
        catch (Exception cleanup)
        {
            failures.Add(Counted(participant, cleanup));
        }

        foreach (var recipient in recipients)
        {
            try
            {
                await safety.BlockAsync(recipient, error, participant.Slot.Name).ConfigureAwait(false);
            }
            catch (Exception close)
            {
                failures.Add(Counted(participant, close));
            }
        }
    }

    /// <summary>Settles the step and reads the final lease outcome, including failure while rolling back.</summary>
    private async ValueTask<(DomainTransactionCompletion Completion, Exception? Error)> SettleAsync(
        ISessionDepartureParticipant participant, ISessionDepartureAction action, StepContext context)
    {
        DomainTransactionLease? lease = null;
        try
        {
            if (participant.Slot.Transaction == SessionDepartureTransaction.Runtime)
            {
                using (transactions.ForbidParticipantTransactions())
                    await action.DepartAsync(context, CancellationToken.None).ConfigureAwait(false);
                return (DomainTransactionCompletion.Open, null);
            }

            lease = transactions.Begin();
            await using (lease)
            {
                using (transactions.ForbidParticipantTransactions())
                    await action.DepartAsync(context, CancellationToken.None).ConfigureAwait(false);
                await lease.CommitAsync(CancellationToken.None).ConfigureAwait(false);
                // A rollback-only step can settle without throwing.
                if (lease.Completion != DomainTransactionCompletion.Committed)
                    throw new InvalidOperationException(
                        $"The departure step of '{participant.GetType().Name}' did not commit ({lease.Completion}).");
            }

            return (lease.Completion, null);
        }
        catch (Exception error)
        {
            var completion = lease?.Completion ?? DomainTransactionCompletion.Open;
            if (lease is not null && TransactionOutcomeUncertainException.Contains(error))
                completion = DomainTransactionCompletion.Uncertain;
            return (completion, error);
        }
    }

    /// <summary>The fixed end of every departure; each part is tried whatever the others did.</summary>
    private void End(SelectedSessionIdentity session, List<Exception> failures)
    {
        // The session's activities go whatever its steps did: an owner whose step failed may still hold an occupancy,
        // and a later session of the character must not be refused for it. Entries are matched by the exact session,
        // so this needs nothing below to have run, and like every part it is tried whatever the others do.
        Run(() => activities.EndSession(session));
        // Runtime state and the selection go only if this exact session still owns them: a successor keeps its own.
        Run(() => runtime.EndExact(session));
        Run(() => sessions.ReleaseExact(session));
        // After the selection is gone: a character that already re-entered elsewhere owns its containers now,
        // and dropping them would unbind a live session.
        Run(() =>
        {
            if (sessions.FindByCharacter(session.CharacterId) is null)
                containers.Clear(session.CharacterId);
        });

        void Run(Action part)
        {
            try { part(); }
            catch (Exception error) { failures.Add(error); }
        }
    }

    private Exception Counted(ISessionDepartureParticipant participant, Exception error)
    {
        // Reported once, by whoever receives the aggregate; this only ties the failure to its participant.
        logger.LogDebug(error, "Session departure participant {Participant} in slot {Slot} failed",
            participant.GetType().Name, participant.Slot?.Name);
        return error;
    }

    private void DemandNoOpenTransaction()
    {
        if (transactions.Current is not null)
            throw new InvalidOperationException(
                "A session departure settles its own steps and cannot run inside an open transaction.");
    }

    private static int OrderOf(SessionDepartureSlot? slot)
    {
        var ordered = SessionDepartureSlots.Ordered;
        for (var index = 0; index < ordered.Count; index++)
            if (ReferenceEquals(ordered[index], slot)) return index;
        return -1;
    }

    private sealed class StepContext(SessionDeparturePlan plan, IEffectFootprintRecorder footprint) : ISessionDepartureContext
    {
        private bool closed;

        public List<ISessionDepartureNotice> Notices { get; } = [];

        public List<ISessionDepartureAction> Next { get; } = [];

        public SelectedSessionIdentity Session => plan.Session;

        public bool NotifiesOwner => plan.NotifiesOwner;

        public IEffectFootprintRecorder Footprint => footprint;

        public void Notify(ISessionDepartureNotice notice)
        {
            ArgumentNullException.ThrowIfNull(notice);
            DemandOpen();
            Notices.Add(notice);
        }

        public void Then(ISessionDepartureAction next)
        {
            ArgumentNullException.ThrowIfNull(next);
            DemandOpen();
            Next.Add(next);
        }

        /// <summary>Ends what this step can hand over; a continuation it left running is refused.</summary>
        public void Close() => closed = true;

        private void DemandOpen()
        {
            if (closed) throw new ParticipantContextException("This departure step has ended and can hand over nothing more.");
        }
    }
}
