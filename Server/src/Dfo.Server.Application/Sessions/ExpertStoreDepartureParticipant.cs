using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Sessions;

/// <summary>The leaver's store visit ends and any store it owns closes; who saw the store is told.</summary>
/// <remarks>
/// <para>
/// Town peers sampled where the leaver stands hear the close together with its departure, so the town audience is
/// sampled before anything moves, exactly as the town departure samples it. A visitor outside that audience still
/// needs its store window closed on the session it opened it on; so do the peers of a store standing in an area its
/// owner has left. The owner itself is told only when it is still on the connection to hear it.
/// </para>
/// <para>Always asked: closing what the exact session owns also ends any visit it was making.</para>
/// </remarks>
internal sealed class ExpertStoreDepartureParticipant(IExpertStoreDomainService expertStores, ITownAreaDomainService townAreas,
    ISelectedSessionDomainService sessions) : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.ExpertStore;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
    {
        var session = capture.Session;
        var standing = townAreas.Find(session.CharacterId) is { } member && member.Session == session ? member : null;
        SelectedSessionIdentity[] peers = standing is null ? [] : [.. TownPeers.Of(townAreas, sessions, standing.Area, session)];
        return ValueTask.FromResult<ISessionDepartureAction?>(new Close(this, standing?.Area, peers));
    }

    private void Depart(ISessionDepartureContext context, TownAreaKey? standingIn, IReadOnlyList<SelectedSessionIdentity> peers)
    {
        if (expertStores.CloseOwned(context.Session) is not { } closure) return;
        var store = closure.Store;
        var closed = new SelectedSessionCleanupNotice(SelectedSessionCleanupNoticeKind.ExpertStoreClosed, store.Owner.WireUserId);
        var inStoreArea = standingIn == store.Area;
        if (context.NotifiesOwner)
            context.Notify(new SessionDepartureOwnerNotice(context.Session.ConnectionId, closed));
        if (inStoreArea && peers.Count > 0)
            context.Notify(new TownPeerDepartureNotice(peers, closed));

        var others = inStoreArea
            ? closure.Visitors.Except(peers)
            : closure.Visitors.Union(TownPeers.Of(townAreas, sessions, store.Area, store.Owner));
        SelectedSessionIdentity[] exact = [.. others.Where(visitor => visitor != store.Owner && sessions.IsInWorld(visitor))];
        if (exact.Length > 0)
            context.Notify(new ExpertStoreVisitorDepartureNotice(closed, exact));
    }

    private sealed class Close(ExpertStoreDepartureParticipant owner, TownAreaKey? standingIn,
        IReadOnlyList<SelectedSessionIdentity> peers) : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            owner.Depart(context, standingIn, peers);
            return ValueTask.CompletedTask;
        }
    }
}
