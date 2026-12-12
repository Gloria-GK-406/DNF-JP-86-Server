using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface IFishingDomainService
{
    ValueTask<ItemDeliveryReceipt?> GrantStarterAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, int? shopId, DateTimeOffset now, CancellationToken ct);
    ValueTask<FishingBaitView?> ReadBaitAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> SampleOnlineAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask<(FishingBaitView? View, ItemDeliveryReceipt? Reward)> ClaimBaitAsync(
        SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask<FishingPondResult?> FishAsync(SelectedSessionIdentity session, BusinessSlot slot, bool automatic,
        DateTimeOffset now, CancellationToken ct);
}

public readonly record struct FishingBaitView(bool Ready, uint ElapsedSeconds, sbyte Stage);
public sealed record FishingPondResult(int BaitId, MaterialDebit Debit, ItemDeliveryReceipt Reward,
    IReadOnlyList<FishingBaitSlot> BaitSlots);
public sealed record FishingBaitSlot(BusinessSlot Slot, InventoryItemCoreState Item);
public sealed record FishingDay(int OnlineSeconds = 0, int Claimed = 0, string? SampleSession = null,
    long SampleAt = 0, DateTimeOffset? LastCatch = null, bool StarterGranted = false);

public interface IFishingPersistence
{
    ValueTask<FishingDay> GetAsync(AccountId account, string season, DateOnly day, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, DateOnly day, FishingDay value, CancellationToken ct);
}
