using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Marriage;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;

namespace Dfo.Server.Protocol.Game.MarriageProposal;

public sealed class MarriageEndProjection(
    ISelectedSessionDomainService sessions, ISelectedCharacterCurrentViewDomainService views,
    TownAreaProjectionDelivery townProjection, IGameCommandOutbox outbox)
{
    public async ValueTask RefreshAsync(NetworkConnectionId origin, SelectedSessionIdentity actor,
        TownReturnAdmission? departure, CancellationToken ct)
    {
        if (departure?.Previous is { } previous && sessions.IsInWorld(actor)
            && await views.TryLoadAsync(actor, ct).ConfigureAwait(false) is { } view)
            await townProjection.ProjectTransferAsync(actor.ConnectionId, actor, view, previous, ct).ConfigureAwait(false);
        if (sessions.IsInWorld(actor))
            await RegisterAsync(origin, actor, EmptyState(), ct).ConfigureAwait(false);
    }

    internal ValueTask NotifyDivorceAsync(NetworkConnectionId origin, SelectedSessionIdentity actor, byte action,
        IGameServerMessage? gold, CancellationToken ct)
    {
        IReadOnlyList<IGameServerMessage> notices = gold is null
            ? [new WeddingDivorceNotification(action)]
            : [gold, new WeddingDivorceNotification(action)];
        return RegisterAsync(origin, actor, notices, ct);
    }

    private static IReadOnlyList<IGameServerMessage> EmptyState() =>
        [new CoupleRoomEmptyCompatibilityMessage(), new WeddingInfoMessage((MarriageInfoSnapshot?)null)];

    private ValueTask RegisterAsync(NetworkConnectionId origin, SelectedSessionIdentity actor,
        IReadOnlyList<IGameServerMessage> messages, CancellationToken ct) =>
        outbox.RegisterExplicitAsync(origin, actor.ConnectionId == origin
            ? new(messages, [])
            : new([], [new(actor.ConnectionId, messages)]), ct);
}
