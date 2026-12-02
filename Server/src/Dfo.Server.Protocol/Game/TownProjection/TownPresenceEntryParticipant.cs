using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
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
        if (!context.SendsTrailingFrames || context.Publication.TownPresence is not { } publication) return;
        var session = context.Session;
        var projections = context.Projections;
        if (!sessions.IsInWorld(session)) return;
        await context.Frames.RegisterExplicitAsync(new GameExplicitMessageDelivery(TownPresenceMessages.ForNewcomer(publication.State), []),
            cancellationToken).ConfigureAwait(false);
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
