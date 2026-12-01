using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Protocol.Game.AntonRaid;
using Dfo.Server.Protocol.Game.GuildPresence;
using Dfo.Server.Protocol.Game.OneToOneChat;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.SessionDeparture;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.UnitedFriend;

namespace Dfo.Server.Testing;

/// <summary>The one departure delivery over every production notice projection, for test worlds.</summary>
/// <remarks>
/// Built the way the protocol fixtures build handlers: a message sender stands for the command outbox and an event
/// service for the command projections, so the frames land in the running job. <c>SessionDepartureCompositionTests</c>
/// holds this list to the projections the slices register, so a new one cannot be missed.
/// </remarks>
internal static class SessionDepartureDeliveries
{
    /// <summary>Every production projection, over what <paramref name="supplied"/> holds.</summary>
    public static IReadOnlyList<ISessionDepartureNoticeProjection> Projections(params object?[] supplied)
    {
        object?[] withSquads = [.. supplied, ProtocolAlgorithmFixture.Create<AntonRaidSquadProjection>(supplied)];
        return
        [
            ProtocolAlgorithmFixture.Create<SessionDepartureOwnerNoticeProjection>(supplied),
            ProtocolAlgorithmFixture.Create<ExpertStoreVisitorDepartureProjection>(supplied),
            ProtocolAlgorithmFixture.Create<TownPeerDepartureProjection>(supplied),
            ProtocolAlgorithmFixture.Create<PartyDepartureNoticeProjection>(supplied),
            ProtocolAlgorithmFixture.Create<AntonRaidDepartureNoticeProjection>(withSquads),
            ProtocolAlgorithmFixture.Create<ConversationDepartureNoticeProjection>(supplied),
            ProtocolAlgorithmFixture.Create<FriendDepartureNoticeProjection>(supplied),
            ProtocolAlgorithmFixture.Create<RecentPartnerDepartureNoticeProjection>(supplied),
            ProtocolAlgorithmFixture.Create<GuildDepartureNoticeProjection>(supplied),
        ];
    }

    /// <summary>The one delivery over every production projection, in <paramref name="ordering"/>.</summary>
    public static SessionDepartureNoticeDelivery Delivery(IOutboundOrdering ordering, params object?[] supplied) =>
        new(Projections([.. supplied, ordering]), ordering);
}
