using System.Runtime.ExceptionServices;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.Dungeons.Departure;

/// <summary>Runs every dungeon departure participant in slot order and registers the frames they hand over.</summary>
/// <remarks>
/// Knows no finish: a new one is a participant and its registration, never a change here. It holds no state of
/// its own, so a departure triggered again runs the participants again, and they make that a no-op. A failing
/// participant loses only its own frames; the others still run, because the domain departure has already
/// committed and a finish skipped now would never be made up.
/// </remarks>
internal sealed class DungeonDepartureCoordinator : IDungeonDepartureTrigger
{
    private readonly IDungeonDepartureParticipant[] participants;
    private readonly IGameCommandOutbox outbox;
    private readonly ILogger<DungeonDepartureCoordinator> logger;

    public DungeonDepartureCoordinator(
        IEnumerable<IDungeonDepartureParticipant> participants,
        IGameCommandOutbox outbox,
        ILogger<DungeonDepartureCoordinator> logger)
    {
        var listed = participants.ToArray();
        foreach (var participant in listed)
        {
            if (OrderOf(participant.Slot) < 0)
                throw new InvalidOperationException(
                    $"Dungeon departure participant '{participant.GetType().FullName}' names slot '{participant.Slot?.Name}', " +
                    $"which is not one of {nameof(DungeonDepartureSlots)}.{nameof(DungeonDepartureSlots.Ordered)}.");
        }

        // OrderBy is stable: within a slot the registration order stands, though nothing may depend on it.
        this.participants = [.. listed.OrderBy(participant => OrderOf(participant.Slot))];
        this.outbox = outbox;
        this.logger = logger;
    }

    public void BeforeWrite(DungeonDeparture departure)
    {
        ArgumentNullException.ThrowIfNull(departure);
        foreach (var participant in participants)
            participant.BeforeWrite(departure);
    }

    public async ValueTask DepartAsync(DungeonDeparture departure, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(departure);
        var failures = new List<Exception>();
        foreach (var participant in participants)
        {
            try
            {
                var context = new Context();
                try
                {
                    await participant.DepartAsync(departure, context, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    context.Close();
                }

                // Only a participant that completed has its frames registered, in the order it handed them over.
                foreach (var (session, frames) in context.Sent)
                    await outbox.RegisterSessionExplicitAsync(session, new(frames, []), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error)
            {
                logger.LogWarning(error,
                    "Dungeon departure participant {Participant} failed for {Reason} of run {Run}",
                    participant.GetType().Name, departure.Reason, departure.Run);
                failures.Add(error);
            }
        }

        if (failures.Count == 1) ExceptionDispatchInfo.Throw(failures[0]);
        if (failures.Count > 1)
            throw new AggregateException("Dungeon departure participants failed.", failures);
    }

    private static int OrderOf(DungeonDepartureSlot? slot)
    {
        var ordered = DungeonDepartureSlots.Ordered;
        for (var index = 0; index < ordered.Count; index++)
            if (ReferenceEquals(ordered[index], slot)) return index;
        return -1;
    }

    private sealed class Context : IDungeonDepartureContext
    {
        private bool closed;

        public List<(SelectedSessionIdentity Session, IReadOnlyList<IGameServerMessage> Frames)> Sent { get; } = [];

        public void Send(SelectedSessionIdentity session, IReadOnlyList<IGameServerMessage> frames)
        {
            ArgumentNullException.ThrowIfNull(session);
            ArgumentNullException.ThrowIfNull(frames);
            if (closed)
                throw new InvalidOperationException("This dungeon departure participant has ended and can hand over nothing more.");
            if (frames.Count > 0) Sent.Add((session, [.. frames]));
        }

        /// <summary>Ends what the participant can hand over; a continuation it left running is refused.</summary>
        public void Close() => closed = true;
    }
}
