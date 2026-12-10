using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface IFarmContentSource
{
    int? FeedSeconds();
}

public interface IFarmDomainService
{
    ValueTask<ItemDeliveryReceipt?> AwardClearAsync(DungeonRunState run, SelectedSessionIdentity player, int level, DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity player, int npcId, DateTimeOffset now, CancellationToken ct);
    ValueTask<FarmResult> PlayAsync(SelectedSessionIdentity player, FarmMove move, CancellationToken ct);
}

public interface IFarmPersistence
{
    ValueTask<FarmProgress?> ReadAsync(AccountId account, string season, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, FarmProgress progress, CancellationToken ct);
}
