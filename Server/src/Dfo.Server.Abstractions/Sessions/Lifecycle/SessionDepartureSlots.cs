namespace Dfo.Server.Abstractions.Sessions.Lifecycle;

/// <summary>The boundary a slot's steps run in.</summary>
public enum SessionDepartureTransaction
{
    /// <summary>No transaction: the step changes runtime state only.</summary>
    Runtime,

    /// <summary>Each step runs in a transaction of its own that the coordinator opens and commits.</summary>
    Durable,
}

/// <summary>A place in the departure order.</summary>
/// <remarks>
/// Compared by reference: a slot is known only when it is one of <see cref="SessionDepartureSlots.Ordered"/>, and
/// a participant naming any other is refused when the coordinator is built.
/// </remarks>
public sealed class SessionDepartureSlot(string name, SessionDepartureTransaction transaction)
{
    public string Name { get; } = name;

    public SessionDepartureTransaction Transaction { get; } = transaction;

    public override string ToString() => Name;
}

/// <summary>The one order of a selected session's departure.</summary>
/// <remarks>
/// The slots with a dependency keep the relative order of the departure steps this replaces: the position is
/// stored before anything moves the character; the run is sampled before the party leaves; the raid lease is
/// released before the dungeon run ends; the duel room after the lobby. The two general slots come last and hold
/// whatever depends on none of them; order within a slot carries no meaning. A new participant without a
/// dependency goes into a general slot and does not touch this table.
/// </remarks>
public static class SessionDepartureSlots
{
    public static SessionDepartureSlot PositionPersistence { get; } = new(nameof(PositionPersistence), SessionDepartureTransaction.Durable);
    public static SessionDepartureSlot CreatureDeparture { get; } = new(nameof(CreatureDeparture), SessionDepartureTransaction.Durable);
    public static SessionDepartureSlot RaidLease { get; } = new(nameof(RaidLease), SessionDepartureTransaction.Runtime);
    public static SessionDepartureSlot IllusionTower { get; } = new(nameof(IllusionTower), SessionDepartureTransaction.Durable);
    public static SessionDepartureSlot BossTower { get; } = new(nameof(BossTower), SessionDepartureTransaction.Durable);
    public static SessionDepartureSlot Party { get; } = new(nameof(Party), SessionDepartureTransaction.Runtime);
    public static SessionDepartureSlot DungeonRun { get; } = new(nameof(DungeonRun), SessionDepartureTransaction.Durable);
    public static SessionDepartureSlot ExpertStore { get; } = new(nameof(ExpertStore), SessionDepartureTransaction.Runtime);
    public static SessionDepartureSlot MarriageHousing { get; } = new(nameof(MarriageHousing), SessionDepartureTransaction.Runtime);
    public static SessionDepartureSlot PvpLobby { get; } = new(nameof(PvpLobby), SessionDepartureTransaction.Runtime);
    public static SessionDepartureSlot PvpRoom { get; } = new(nameof(PvpRoom), SessionDepartureTransaction.Durable);
    public static SessionDepartureSlot Conversation { get; } = new(nameof(Conversation), SessionDepartureTransaction.Runtime);
    public static SessionDepartureSlot GeneralRuntime { get; } = new(nameof(GeneralRuntime), SessionDepartureTransaction.Runtime);
    public static SessionDepartureSlot GeneralDurable { get; } = new(nameof(GeneralDurable), SessionDepartureTransaction.Durable);

    public static IReadOnlyList<SessionDepartureSlot> Ordered { get; } =
    [
        PositionPersistence,
        CreatureDeparture,
        RaidLease,
        IllusionTower,
        BossTower,
        Party,
        DungeonRun,
        ExpertStore,
        MarriageHousing,
        PvpLobby,
        PvpRoom,
        Conversation,
        GeneralRuntime,
        GeneralDurable,
    ];
}
