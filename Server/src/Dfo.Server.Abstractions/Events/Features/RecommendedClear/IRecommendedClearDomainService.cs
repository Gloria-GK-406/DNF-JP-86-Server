using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Events;

public interface IRecommendedClearDomainService
{
    ValueTask RecordAsync(DungeonClearSettled clear, CancellationToken ct);
}
