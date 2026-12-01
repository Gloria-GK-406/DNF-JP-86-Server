using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Marriage;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;

namespace Dfo.Server.Protocol.Game.MarriageProposal;

public sealed class MarriageEndProjection(
    ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService onlineCharacters,
    IMarriageHousingSessionDomainService housingSessions, ITownTransitDomainService transit,
    ITownMovementDomainService towns, ISelectedCharacterCurrentViewDomainService views,
    TownAreaProjectionDelivery townProjection, IGameCommandOutbox outbox)
{
    public async ValueTask RefreshAsync(NetworkConnectionId deletionConnection, CharacterId character, CancellationToken ct)
    {
        if (!sessions.TryGetInWorld(character, out var actor)) return;
        await LeaveHousingAsync(actor, ct).ConfigureAwait(false);
        if (sessions.IsInWorld(actor))
            await RegisterAsync(deletionConnection, actor, EmptyState(), ct).ConfigureAwait(false);
    }

    internal async ValueTask DivorceAsync(NetworkConnectionId origin, CharacterId character, byte action,
        IGameServerMessage? gold, CancellationToken ct)
    {
        if (!sessions.TryGetInWorld(character, out var actor)) return;
        IReadOnlyList<IGameServerMessage> notices = gold is null
            ? [new WeddingDivorceNotification(action)]
            : [gold, new WeddingDivorceNotification(action)];
        await RegisterAsync(origin, actor, notices, ct).ConfigureAwait(false);
        await LeaveHousingAsync(actor, ct).ConfigureAwait(false);
        if (sessions.IsInWorld(actor))
            await RegisterAsync(origin, actor, EmptyState(), ct).ConfigureAwait(false);
    }

    private async ValueTask LeaveHousingAsync(SelectedSessionIdentity actor, CancellationToken ct)
    {
        if (onlineCharacters.StandingOf(actor) is { Area.TownId: CoupleRoomTown.Id } previous
            && await views.TryLoadAsync(actor, ct).ConfigureAwait(false) is { } view)
        {
            var spawn = view.World.Channel.Spawn;
            var home = housingSessions.ReturnFor(actor)
                ?? new CharacterPositionState(spawn.TownId, spawn.AreaId, spawn.X, spawn.Y, spawn.Direction);
            var visible = await towns.SharesTownPresenceAsync(home.TownId, home.AreaId, ct).ConfigureAwait(false);
            if (await transit.CrossAsync(actor, previous.Area.ChannelId, home.TownId, home.AreaId, home.X, home.Y, visible, ct)
                    .ConfigureAwait(false) is not null)
                await townProjection.ProjectTransferAsync(actor.ConnectionId, actor, view, previous, ct).ConfigureAwait(false);
        }
    }

    private static IReadOnlyList<IGameServerMessage> EmptyState() =>
        [new CoupleRoomEmptyCompatibilityMessage(), new WeddingInfoMessage((MarriageInfoSnapshot?)null)];

    private ValueTask RegisterAsync(NetworkConnectionId origin, SelectedSessionIdentity actor,
        IReadOnlyList<IGameServerMessage> messages, CancellationToken ct) =>
        outbox.RegisterExplicitAsync(origin, actor.ConnectionId == origin
            ? new(messages, [])
            : new([], [new(actor.ConnectionId, messages)]), ct);
}
