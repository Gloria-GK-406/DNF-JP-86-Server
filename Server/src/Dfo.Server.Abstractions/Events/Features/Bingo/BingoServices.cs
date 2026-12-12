using Dfo.Server.Data.World;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Abstractions.Events;

public interface IBingoDomainService
{
    ValueTask RecordClearAsync(DungeonClearSettled clear, CancellationToken ct);
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity player, int npcId, DateTimeOffset at, CancellationToken ct);
}
