using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public enum FishingAction { Help, Bait, Cast, Reel, Cancel, Exchange }

public sealed record FishingResult(string Message, IReadOnlyList<MaterialDebit>? Debits = null,
    ItemDeliveryReceipt? Delivery = null);

public interface IFishingDomainService
{
    ValueTask<ItemDeliveryReceipt?> GrantStarterAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, int? shopId, DateTimeOffset now, CancellationToken ct);
    ValueTask<FishingBaitView?> ReadBaitAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> SampleOnlineAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask<(FishingBaitView? View, ItemDeliveryReceipt? Reward)> ClaimNativeBaitAsync(
        SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask<FishingPondResult?> FishNativeAsync(SelectedSessionIdentity session, BusinessSlot slot, bool automatic,
        DateTimeOffset now, CancellationToken ct);
    ValueTask<FishingResult> PlayAsync(SelectedSessionIdentity session, FishingAction action, int tier,
        DateTimeOffset now, CancellationToken ct);
}

public sealed record FishingCast(Guid InstanceId, int CharacterId, string Connection, long Generation, byte Area,
    long Revision, int Tier, int CatchItemId, DateTimeOffset ReadyAt, DateTimeOffset EndsAt);

public sealed record FishingDay(bool BaitClaimed = false, int Attempts = 0, FishingCast? Pending = null);

public readonly record struct FishingBaitView(bool Ready, uint ElapsedSeconds, sbyte Stage);
public sealed record FishingPondResult(int BaitId, MaterialDebit Debit, ItemDeliveryReceipt Reward,
    IReadOnlyList<FishingBaitSlot> BaitSlots);
public sealed record FishingBaitSlot(BusinessSlot Slot, InventoryItemCoreState Item);
public sealed record FishingNativeDay(int OnlineSeconds = 0, int Claimed = 0, string? SampleSession = null,
    long SampleAt = 0, DateTimeOffset? LastCatch = null, bool StarterGranted = false);

public interface IFishingPersistence
{
    ValueTask<FishingNativeDay> GetNativeAsync(AccountId account, string season, DateOnly day, CancellationToken ct);
    ValueTask SaveNativeAsync(AccountId account, string season, DateOnly day, FishingNativeDay value, CancellationToken ct);
    ValueTask<FishingDay> GetAsync(AccountId account, string season, DateOnly day, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, DateOnly day, FishingDay value, CancellationToken ct);
}
