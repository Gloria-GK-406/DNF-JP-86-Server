using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.ManagedEvents;

internal enum ManagedEventClientMoment
{
    Entry,
    Refresh,
    TownReturn,
    TownAreaEntering,
    TownAreaArrival,
    CarriedItemsChanged,
    /// <summary>A fatigue frame was just projected: on a room move, a fatigue refresh or dungeon entry.</summary>
    FatigueProjected,
    /// <summary>A selection entered the world and its town frames were sent; only when the trailing frames are sent.</summary>
    Published,
}

internal enum ManagedEventClientAnchor
{
    EntryBeforeCharacter,
    EntryBeforeSkills,
    EntryAfterInformation,
    EntryAfterSchedules,
    EntryFatigueAcceleration,
    RefreshAfterInformation,
    RefreshAfterSchedules,
    RefreshTail,
    AfterTownReturn,
    BeforeTownAreaArrival,
    AfterTownAreaArrival,
    AfterCarriedItemsChanged,
    AfterFatigue,
    PublishedAfterTown,
}

internal readonly record struct ManagedEventClientPlacement(ManagedEventClientAnchor Anchor, int Order)
{
    public ManagedEventClientMoment Moment => Anchor switch
    {
        ManagedEventClientAnchor.EntryBeforeCharacter or ManagedEventClientAnchor.EntryBeforeSkills or ManagedEventClientAnchor.EntryAfterInformation
            or ManagedEventClientAnchor.EntryAfterSchedules or ManagedEventClientAnchor.EntryFatigueAcceleration =>
            ManagedEventClientMoment.Entry,
        ManagedEventClientAnchor.RefreshAfterInformation or ManagedEventClientAnchor.RefreshAfterSchedules
            or ManagedEventClientAnchor.RefreshTail => ManagedEventClientMoment.Refresh,
        ManagedEventClientAnchor.AfterTownReturn => ManagedEventClientMoment.TownReturn,
        ManagedEventClientAnchor.BeforeTownAreaArrival => ManagedEventClientMoment.TownAreaEntering,
        ManagedEventClientAnchor.AfterTownAreaArrival => ManagedEventClientMoment.TownAreaArrival,
        ManagedEventClientAnchor.AfterCarriedItemsChanged => ManagedEventClientMoment.CarriedItemsChanged,
        ManagedEventClientAnchor.AfterFatigue => ManagedEventClientMoment.FatigueProjected,
        ManagedEventClientAnchor.PublishedAfterTown => ManagedEventClientMoment.Published,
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

    internal sealed record TownAreaEntering(SelectedSessionIdentity Session, DateTimeOffset At, byte TownId, byte AreaId)
        : ManagedEventClientContext(Session, At, ManagedEventClientMoment.TownAreaEntering);

    internal sealed record TownAreaArrival(SelectedSessionIdentity Session, DateTimeOffset At, byte TownId, byte AreaId)
        : ManagedEventClientContext(Session, At, ManagedEventClientMoment.TownAreaArrival);

    internal sealed record CarriedItemsChanged(SelectedSessionIdentity Session, DateTimeOffset At, IReadOnlyList<int> ItemIds)
        : ManagedEventClientContext(Session, At, ManagedEventClientMoment.CarriedItemsChanged);

    internal sealed record FatigueProjected(SelectedSessionIdentity Session, DateTimeOffset At)
        : ManagedEventClientContext(Session, At, ManagedEventClientMoment.FatigueProjected);

    /// <param name="At">The selection's <c>PreparedAt</c>.</param>
    internal sealed record Published(SelectedSessionIdentity Session, DateTimeOffset At)
        : ManagedEventClientContext(Session, At, ManagedEventClientMoment.Published);
}

/// <param name="Anchor">
/// Null places the frames at the one anchor the participant declared for the current moment, so a participant
/// with one anchor per moment does not restate its registration.
/// </param>
internal sealed record ManagedEventClientContribution(ManagedEventClientAnchor? Anchor,
    IReadOnlyList<IGameServerMessage> Frames)
{
    public ManagedEventClientContribution(IReadOnlyList<IGameServerMessage> frames) : this(null, frames) { }
}

/// <summary>Runs once per declared moment and returns frames for its registered anchors.</summary>
internal interface IManagedEventClientParticipant
{
    ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken cancellationToken);
}
