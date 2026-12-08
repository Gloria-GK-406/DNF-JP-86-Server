namespace Dfo.Server.Protocol.Game.SessionDeparture;

/// <summary>A place in the order a departure's notices are registered in.</summary>
/// <remarks>
/// Compared by reference: a segment is known only when it is one of <see cref="SessionDepartureNoticeSegments.Ordered"/>,
/// and a projection naming any other is refused when the delivery is built.
/// </remarks>
internal sealed class SessionDepartureNoticeSegment(string name)
{
    public string Name { get; } = name;

    public override string ToString() => Name;
}

/// <summary>The one order of a departure's notices (XO-5).</summary>
/// <remarks>
/// The leaver's own required notices come first; the delivery registers them Required and everything after
/// them BestEffort, so a failed owner delivery skips the rest (DR-10). The segments after it keep the order
/// the departure has always been announced in. A notice without an order of its own goes into
/// <see cref="General"/>, which never precedes the owner.
/// </remarks>
internal static class SessionDepartureNoticeSegments
{
    public static SessionDepartureNoticeSegment OwnerRequired { get; } = new(nameof(OwnerRequired));
    public static SessionDepartureNoticeSegment ExpertStoreVisitors { get; } = new(nameof(ExpertStoreVisitors));
    public static SessionDepartureNoticeSegment PublicUpgrade { get; } = new(nameof(PublicUpgrade));
    public static SessionDepartureNoticeSegment TownPeers { get; } = new(nameof(TownPeers));
    public static SessionDepartureNoticeSegment Party { get; } = new(nameof(Party));
    public static SessionDepartureNoticeSegment Raid { get; } = new(nameof(Raid));
    public static SessionDepartureNoticeSegment Conversation { get; } = new(nameof(Conversation));
    public static SessionDepartureNoticeSegment Friend { get; } = new(nameof(Friend));
    public static SessionDepartureNoticeSegment RecentPartner { get; } = new(nameof(RecentPartner));
    public static SessionDepartureNoticeSegment Guild { get; } = new(nameof(Guild));
    public static SessionDepartureNoticeSegment General { get; } = new(nameof(General));

    public static IReadOnlyList<SessionDepartureNoticeSegment> Ordered { get; } =
    [
        OwnerRequired,
        ExpertStoreVisitors,
        PublicUpgrade,
        TownPeers,
        Party,
        Raid,
        Conversation,
        Friend,
        RecentPartner,
        Guild,
        General,
    ];
}
