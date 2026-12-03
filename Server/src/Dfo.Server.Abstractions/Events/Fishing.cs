using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public enum FishingAction { Help, Bait, Cast, Reel, Cancel, Exchange }

public sealed record FishingResult(string Message, IReadOnlyList<MaterialDebit>? Debits = null,
    ItemDeliveryReceipt? Delivery = null);

public interface IFishingDomainService
{
    ValueTask<FishingResult> PlayAsync(SelectedSessionIdentity session, FishingAction action, int tier,
        DateTimeOffset now, CancellationToken ct);
}

public sealed record FishingCast(Guid InstanceId, int CharacterId, string Connection, long Generation, byte Area,
    long Revision, int Tier, int CatchItemId, DateTimeOffset ReadyAt, DateTimeOffset EndsAt);

public sealed record FishingDay(bool BaitClaimed = false, int Attempts = 0, FishingCast? Pending = null);

public interface IFishingPersistence
{
    ValueTask<FishingDay> GetAsync(AccountId account, string season, DateOnly day, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, DateOnly day, FishingDay value, CancellationToken ct);
}
