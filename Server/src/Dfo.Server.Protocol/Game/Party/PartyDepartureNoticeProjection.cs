using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Protocol.Game.SessionDeparture;

namespace Dfo.Server.Protocol.Game.Party;

/// <summary>The leaver's party change, through the party's own stages, to the recipients sampled when it changed.</summary>
/// <remarks>The party stages keep their own XO-6 order and revision watermark inside the departure's group.</remarks>
internal sealed class PartyDepartureNoticeProjection(ICommandProjections projections, IPartyProjectionStateDomainService projectionState,
    IPartyService parties, IOutboundOrdering ordering) : SessionDepartureNoticeProjection<PartyDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.Party;

    protected override async ValueTask ProjectAsync(IReadOnlyList<PartyDepartureNotice> notices, CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
            await PartyNotificationStages.DeliverPartyNotificationsAsync(projections, projectionState, parties, ordering,
                notice.Notifications, notice.Recipients, cancellationToken).ConfigureAwait(false);
    }
}
