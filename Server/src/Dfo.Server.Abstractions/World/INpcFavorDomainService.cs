using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

public enum NpcGiftRefusal
{
    None,
    Ineligible,
    ItemUnavailable,
    DailyLimit,
    PointCap,
}

public sealed record NpcGiftResult(NpcGiftRefusal Refusal, int Points = 0, ushort Increase = 0, byte GiftsUsed = 0,
    InventoryItemCoreState? Remaining = null);

public interface INpcFavorDomainService
{
    ValueTask<NpcGiftResult> GiveAsync(SelectedSessionIdentity session, int npcId, BusinessSlot source, CancellationToken ct);
    ValueTask<bool> DyeAsync(SelectedSessionIdentity session, int npcId, IReadOnlyList<NpcDyeColor> colors, CancellationToken ct);
    ValueTask<IReadOnlyList<NpcFavorSnapshotEntry>> GetSnapshotAsync(CharacterId character, DateTimeOffset at, CancellationToken ct);
}
