using System.Collections.Immutable;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.ManagedEvents;

internal sealed class ManagedEventClientProjection(IEnumerable<RegisteredManagedEventClientParticipant> participants,
    IParticipantTransactionFence transactions)
{
    private readonly ImmutableArray<RegisteredManagedEventClientParticipant> participants = [.. participants];

    public async ValueTask<ManagedEventClientFrames> ComposeAsync(ManagedEventClientContext context, CancellationToken cancellationToken)
    {
        // Entry participants read within the coordinator's transaction, including across awaits.
        using var fence = context.Moment == ManagedEventClientMoment.Entry ? transactions.ForbidParticipantTransactions() : null;
        var frames = new Dictionary<ManagedEventClientAnchor, SortedDictionary<int, IReadOnlyList<IGameServerMessage>>>();
        foreach (var registration in participants)
        {
            var placements = registration.Registration.Placements.Where(x => x.Moment == context.Moment)
                .ToDictionary(x => x.Anchor, x => x.Order);
            if (placements.Count == 0) continue;

            var contributions = await registration.Participant.ComposeAsync(context, cancellationToken).ConfigureAwait(false);
            foreach (var contribution in contributions)
            {
                var anchor = contribution.Anchor ?? (placements.Count == 1 ? placements.Keys.Single()
                    : throw new InvalidOperationException(
                        $"{registration.Registration.ParticipantType.Name} declared several anchors for {context.Moment} and must name one."));
                if (!placements.TryGetValue(anchor, out var order))
                    throw new InvalidOperationException($"{registration.Registration.ParticipantType.Name} did not declare {anchor} for {context.Moment}.");
                if (!frames.TryGetValue(anchor, out var ordered))
                    frames.Add(anchor, ordered = new());
                if (!ordered.TryAdd(order, contribution.Frames))
                    throw new InvalidOperationException($"{registration.Registration.ParticipantType.Name} returned frames for {anchor} more than once.");
            }
        }
        return new ManagedEventClientFrames(frames.ToDictionary(x => x.Key,
            x => x.Value.Values.SelectMany(batch => batch).ToArray()));
    }

    /// <summary>Frames activities place right after a projected fatigue frame; all are notifications.</summary>
    public async ValueTask<IReadOnlyList<IGameNotiMessage>> AfterFatigueAsync(SelectedSessionIdentity session,
        DateTimeOffset at, CancellationToken cancellationToken) =>
        (await ComposeAsync(new ManagedEventClientContext.FatigueProjected(session, at), cancellationToken).ConfigureAwait(false))
            .At(ManagedEventClientAnchor.AfterFatigue)
            .Select(frame => frame as IGameNotiMessage
                ?? throw new InvalidOperationException($"{frame.GetType().Name} cannot follow the fatigue frame."))
            .ToArray();

    public static IReadOnlyList<IGameServerMessage> EventBlock(EventPlayerSnapshot? snapshot,
        IReadOnlyList<IGameServerMessage> afterInformation, IReadOnlyList<IGameServerMessage> afterSchedules) =>
        snapshot is null ? [new ServerEventBaselineMessage()] :
        [
            new EventInformationMessage(snapshot.Information),
            .. afterInformation,
            .. snapshot.ScheduledDungeons.Select(state => new ScheduledDungeonStateMessage(state)),
            .. snapshot.ScheduledActivities.Select(state => new ScheduledActivityStateMessage(state)),
            .. snapshot.ScheduledQuests.Select(state => new ScheduledQuestStateMessage(state)),
            .. afterSchedules,
        ];
}

internal sealed class ManagedEventClientFrames(IReadOnlyDictionary<ManagedEventClientAnchor, IGameServerMessage[]> frames)
{
    public static ManagedEventClientFrames Empty { get; } = new(new Dictionary<ManagedEventClientAnchor, IGameServerMessage[]>());

    public IReadOnlyList<IGameServerMessage> At(ManagedEventClientAnchor anchor) =>
        frames.TryGetValue(anchor, out var messages) ? messages : [];

    public FatigueAccelerationStateMessage? FatigueAccelerationOverride() =>
        At(ManagedEventClientAnchor.EntryFatigueAcceleration) switch
        {
            [] => null,
            [FatigueAccelerationStateMessage message] => message,
            _ => throw new InvalidOperationException("The entry fatigue acceleration override requires one fatigue acceleration frame."),
        };
}
