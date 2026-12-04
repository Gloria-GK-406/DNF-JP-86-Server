using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.TownProjection;

/// <summary>Shows the newcomer its town and the town the newcomer, as publication planned it.</summary>
/// <remarks>
/// Only when the frames after the completion marker are sent and publication planned a town presence. Each part
/// goes out only while the session is still in the world: the newcomer's own town frames, the parties it observes,
/// then the town peers' arrival notice with the exact-recipient retry and the refresh of the parties those peers
/// observe. The party refreshes use the projection helpers over the coordinator's projections, so they register at
/// once like everything else here.
/// </remarks>
internal sealed class TownPresenceEntryParticipant(ISelectedSessionDomainService sessions, ITownAreaDomainService townAreas,
    IPartyProjectionStateDomainService projectionState, IPartyService parties) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.Town;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (!context.SendsTrailingFrames) return;
        var publication = context.Publication.TownPresence;
        var spawn = context.Snapshot.World.Channel.Spawn;
        if (publication is null && !spawn.AnnounceAreaOnEntry) return;
        var session = context.Session;
        var projections = context.Projections;
        if (!sessions.IsInWorld(session)) return;
        IReadOnlyList<IGameServerMessage> frames = publication is not null ? TownPresenceMessages.ForNewcomer(publication.State)
            : [new AreaUsersNotification(spawn.TownId, spawn.AreaId,
                [new AreaUserPresence(session.WireUserId, spawn.X, spawn.Y, spawn.Direction, spawn.AreaState)])];
        // A nonstandard landing needs the same own-position and roster pair as a town crossing.
        if (spawn.AnnounceAreaOnEntry)
            frames = [new UserAreaNotification(session.WireUserId, spawn, spawn.AreaId), .. frames];
        await context.Frames.RegisterExplicitAsync(new GameExplicitMessageDelivery(frames, []),
            cancellationToken).ConfigureAwait(false);
        if (publication is null) return;
        if (!sessions.IsInWorld(session)) return;
        await PartyTownProjection.PartyTownRefreshObservedPartiesAsync(townAreas, projections, projectionState, parties, [session],
            cancellationToken).ConfigureAwait(false);
        if (!sessions.IsInWorld(session)) return;
        var registered = await PartyExactNotificationDelivery.PublishWithRetryAsync(projections, publication.Audience,
            new TownParticipantPublished(publication.State), cancellationToken).ConfigureAwait(false);
        if (!registered.Registered.IsEmpty)
            await PartyTownProjection.PartyTownRefreshObservedPartiesAsync(townAreas, projections, projectionState, parties,
                registered.Registered, cancellationToken).ConfigureAwait(false);
    }
}
