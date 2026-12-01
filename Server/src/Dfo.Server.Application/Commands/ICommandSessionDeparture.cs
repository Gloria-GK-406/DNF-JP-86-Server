using System.Collections.Frozen;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Commands;

/// <summary>An exact selected session's departure, run for a command that holds the selected-session lifecycle.</summary>
/// <remarks>
/// It never joins a work unit: the departure settles each of its steps on its own, so it runs only when the
/// request has no unit open and every operation it started has completed. It grants no ordinary work.
/// </remarks>
public interface ICommandSessionDeparture
{
    /// <summary>Records the fixed delivery failure of the live disconnected lifecycle on its own request.</summary>
    void RecordDisconnectedDeliveryFailure(CommandExecutionContext context, Exception cause);

    /// <summary>Runs the departure of <paramref name="session"/> and delivers its notices.</summary>
    /// <param name="notifyOwner">Whether the leaving session itself receives the required owner notices.</param>
    /// <exception cref="SessionDepartureFailure">Some step failed; the rest ran and their notices were delivered.</exception>
    ValueTask<SessionDepartureResult> DepartAsync(CommandExecutionContext context, SelectedSessionIdentity session,
        bool notifyOwner, CancellationToken cancellationToken);
}

internal sealed class CommandSessionDeparture(SessionDepartureCoordinator coordinator) : ICommandSessionDeparture
{
    public void RecordDisconnectedDeliveryFailure(CommandExecutionContext context, Exception cause)
    {
        var request = context.Request;
        if (context.CommandType != typeof(DisconnectedLifecycleCommand) || request is not CommandRequestContext.TrustedInternal
            { Origin.Kind: GameplayCallSource.Lifecycle, Origin.SourceConnection: null, DisconnectedLifecycleCleanup: true }
            || request.IsClosed || GameplayJob.Current?.Id != ((CommandRequestContext.TrustedInternal)request).Origin.Chain.Id)
            throw new InvalidOperationException("Only the live disconnected lifecycle may record its fixed cleanup delivery failure.");
        request.Failed(cause);
    }

    public ValueTask<SessionDepartureResult> DepartAsync(CommandExecutionContext context, SelectedSessionIdentity session,
        bool notifyOwner, CancellationToken cancellationToken)
    {
        var request = context.Request ?? throw new InvalidOperationException("An explicit departure request is required.");
        object invocation;
        try { invocation = request.BeginSelectedSessionCleanup(null); }
        catch (Exception error) { request.Failed(error); GameplayJob.RecordProgramError(error); throw; }
        var operation = RunAsync().AsTask();
        request.TrackOperation(operation);
        return new(operation);

        async ValueTask<SessionDepartureResult> RunAsync()
        {
            try
            {
                var plan = await coordinator.CaptureAsync(session, notifyOwner).ConfigureAwait(false);
                // The owners are fixed by sampling, before any step runs: a departure may settle more exact
                // sessions than its own, and no step may widen that set.
                using var footprint = new DepartureFootprint(request, invocation, plan.Owners);
                return await coordinator.DepartAsync(plan, footprint, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) { request.Failed(error); throw; }
            finally { request.EndSelectedSessionCleanup(invocation); }
        }
    }

    private sealed class DepartureFootprint(CommandRequestContext request, object invocation,
        FrozenSet<SelectedSessionIdentity> owners) : IEffectFootprintRecorder, IDisposable
    {
        private bool closed;

        private void Demand(SelectedSessionIdentity owner)
        {
            try
            {
                request.DemandSelectedSessionCleanup(invocation, null);
                if (closed || owner is null || !owners.Contains(owner))
                    throw new InvalidOperationException("The departure footprint has ended or does not own this exact session.");
            }
            catch (Exception error) { request.Failed(error); GameplayJob.RecordProgramError(error); throw; }
        }

        public void DemandActive(SelectedSessionIdentity owner) => Demand(owner);

        public void DemandEffects(EffectFootprintOwner owner)
        {
            if (owner?.Session is not { } session || session.AccountId != owner.AccountId || session.CharacterId != owner.CharacterId)
            {
                var error = new InvalidOperationException("A departure requires an exact matching effect owner.");
                request.Failed(error); GameplayJob.RecordProgramError(error); throw error;
            }
            Demand(session);
        }

        public void RecordEffects(EffectFootprintOwner owner, IReadOnlyList<AppliedEffect> applied)
        { DemandEffects(owner); ArgumentNullException.ThrowIfNull(applied); }

        public void RecordInventorySlots(SelectedSessionIdentity owner, IReadOnlyList<BusinessSlot> slots)
        { Demand(owner); ArgumentNullException.ThrowIfNull(slots); }

        public void RecordRentalState(SelectedSessionIdentity owner) => Demand(owner);

        public void Dispose() => closed = true;
    }
}
