using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Persistence;

public interface IEquipmentUnlockDeadlineTable
{
    ValueTask<IReadOnlyList<DueEquipmentUnlock>> ReadDueAsync(DateTimeOffset at, CharacterId? character,
        int limit, CancellationToken ct);
}
