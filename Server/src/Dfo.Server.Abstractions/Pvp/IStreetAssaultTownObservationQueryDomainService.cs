using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Pvp;

/// <summary>Figures already projected to an exact observer visit and retained on a town roster refresh.</summary>
public interface IStreetAssaultTownObservationQueryDomainService
{
    IReadOnlyList<StreetAssaultObservedFighter> ReadFor(SelectedSessionIdentity observer, byte townId, byte areaId);
}

public sealed record StreetAssaultObservedFighter(CharacterId CharacterId, EntrySpawnState Position, byte HealthPercent);
