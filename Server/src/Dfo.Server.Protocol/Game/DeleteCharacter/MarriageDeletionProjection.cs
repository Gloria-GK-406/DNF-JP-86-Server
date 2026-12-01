using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Marriage;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.MarriageProposal;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;

namespace Dfo.Server.Protocol.Game.DeleteCharacter;

public sealed class MarriageDeletionProjection(
    ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService onlineCharacters,
    IMarriageHousingSessionDomainService housingSessions, ITownTransitDomainService transit,
    ITownMovementDomainService towns, ISelectedCharacterCurrentViewDomainService views,
    TownAreaProjectionDelivery townProjection, IGameCommandOutbox outbox)
{
    public async ValueTask RefreshAsync(NetworkConnectionId deletionConnection, CharacterId character, CancellationToken ct)
    {
        if (!sessions.TryGetInWorld(character, out var actor)) return;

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

        if (sessions.IsInWorld(actor))
            await outbox.RegisterExplicitAsync(deletionConnection,
                new([], [new(actor.ConnectionId,
                    [new CoupleRoomEmptyCompatibilityMessage(), new WeddingInfoMessage((MarriageInfoSnapshot?)null)])]),
                ct).ConfigureAwait(false);
    }
}
