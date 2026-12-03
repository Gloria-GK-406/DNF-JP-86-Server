using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.ManagedEvents;

internal enum ManagedEventClientMoment
{
    Entry,
    Refresh,
    TownReturn,
}

internal enum ManagedEventClientAnchor
{
    EntryBeforeSkills,
    EntryAfterInformation,
    EntryAfterSchedules,
    EntryFatigueAcceleration,
    RefreshAfterInformation,
    RefreshAfterSchedules,
    RefreshTail,
    AfterTownReturn,
}

internal readonly record struct ManagedEventClientPlacement(ManagedEventClientAnchor Anchor, int Order)
{
    public ManagedEventClientMoment Moment => Anchor switch
    {
        ManagedEventClientAnchor.EntryBeforeSkills or ManagedEventClientAnchor.EntryAfterInformation
            or ManagedEventClientAnchor.EntryAfterSchedules or ManagedEventClientAnchor.EntryFatigueAcceleration =>
            ManagedEventClientMoment.Entry,
        ManagedEventClientAnchor.RefreshAfterInformation or ManagedEventClientAnchor.RefreshAfterSchedules
            or ManagedEventClientAnchor.RefreshTail => ManagedEventClientMoment.Refresh,
        ManagedEventClientAnchor.AfterTownReturn => ManagedEventClientMoment.TownReturn,
        _ => throw new ArgumentOutOfRangeException(nameof(Anchor)),
    };
}

internal abstract record ManagedEventClientContext(SelectedSessionIdentity Session, DateTimeOffset At, ManagedEventClientMoment Moment)
{
    internal sealed record Entry(SelectedSessionIdentity Session, SelectCharacterResult Snapshot)
        : ManagedEventClientContext(Session, Snapshot.World.PreparedAt, ManagedEventClientMoment.Entry);

    internal sealed record Refresh(SelectedSessionIdentity Session, DateTimeOffset At, EventRefreshReason Reason)
        : ManagedEventClientContext(Session, At, ManagedEventClientMoment.Refresh);

    internal sealed record TownReturn(SelectedSessionIdentity Session, SelectCharacterResult Snapshot, bool OwnState)
        : ManagedEventClientContext(Session, Snapshot.World.PreparedAt, ManagedEventClientMoment.TownReturn);
}

internal sealed record ManagedEventClientContribution(ManagedEventClientAnchor Anchor,
    IReadOnlyList<GameStateSynchronizationMessage> Frames);

/// <summary>Runs once per declared moment and returns frames for its registered anchors.</summary>
internal interface IManagedEventClientParticipant
{
    ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken cancellationToken);
}
