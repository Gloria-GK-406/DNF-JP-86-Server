using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Abstractions.World;

public sealed record TownNpcPlacement(byte TownId, byte AreaId, TownNpcPosition Position, bool FacesLeft);

public sealed record TownNpcDisplay(TownNpcPlacement Placement, bool Visible);

public interface IActivityTownNpcDomainService
{
    ValueTask<IReadOnlyList<TownNpcDisplay>> ReadDisplaysAsync(byte townId, byte areaId, int? changedEventId,
        DateTimeOffset? at, CancellationToken ct);
}
