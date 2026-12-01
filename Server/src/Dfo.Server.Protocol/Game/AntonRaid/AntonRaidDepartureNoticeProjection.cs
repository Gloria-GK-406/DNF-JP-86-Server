using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Protocol.Game.SessionDeparture;

namespace Dfo.Server.Protocol.Game.AntonRaid;

/// <summary>The raid squads the released lease rebuilt, then the recruitment change, to the raid's audience.</summary>
internal sealed class AntonRaidDepartureNoticeProjection(AntonRaidSquadProjection squads, ICommandProjections projections)
    : SessionDepartureNoticeProjection<AntonRaidDepartureNotice>
{
    public override SessionDepartureNoticeSegment Segment => SessionDepartureNoticeSegments.Raid;

    protected override async ValueTask ProjectAsync(IReadOnlyList<AntonRaidDepartureNotice> notices, CancellationToken cancellationToken)
    {
        foreach (var notice in notices)
        {
            await squads.DeliverAsync(notice.Change.Squads, cancellationToken).ConfigureAwait(false);
            await AntonRaidRecruitmentProjection.DeliverAsync(projections, notice.Change, cancellationToken).ConfigureAwait(false);
        }
    }
}
