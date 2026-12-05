using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public enum HugePumpkinAction { Status, Hit, Trade }

public enum HugePumpkinOutcome { Closed, TownOnly, LevelTooLow, Ready, Defeated, NoAxe, NoFragment, Hit, Traded }

public sealed record HugePumpkinResult(HugePumpkinOutcome Outcome, int MaximumHp = 0, int RemainingHp = 0)
{
    public MaterialDebit? Debit { get; init; }
    public ItemDeliveryReceipt? Delivery { get; init; }
    public int StageReward { get; init; }
    public bool CanShowNativeStatus => MaximumHp > 0;
}

public interface IHugePumpkinDomainService
{
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now, CancellationToken ct);

    ValueTask<ItemDeliveryReceipt?> AwardClearAsync(DungeonRunState run, SelectedSessionIdentity session, int level,
        DateTimeOffset now, CancellationToken ct);

    ValueTask<HugePumpkinResult> ActAsync(SelectedSessionIdentity session, HugePumpkinAction action,
        DateTimeOffset now, CancellationToken ct);
}

public interface IHugePumpkinPersistence
{
    ValueTask<int?> RemainingHpAsync(string season, CancellationToken ct);
    ValueTask SaveRemainingHpAsync(string season, int hp, CancellationToken ct);
}
