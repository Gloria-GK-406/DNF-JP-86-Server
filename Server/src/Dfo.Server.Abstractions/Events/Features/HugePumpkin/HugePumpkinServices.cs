using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Characters;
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

public static class HugePumpkinDailyBuff
{
    public const int EventId = 2289;
    public const string ResetSignal = "day-reset";
    public static IReadOnlyList<int> Tiers { get; } = Array.AsReadOnly(new[] { 1093, 1094, 1095, 1096 });
}

public interface IHugePumpkinDomainService
{
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now, CancellationToken ct);

    ValueTask<ItemDeliveryReceipt?> AwardClearAsync(DungeonRunState run, SelectedSessionIdentity session, int level,
        DateTimeOffset now, CancellationToken ct);

    ValueTask<HugePumpkinResult> ActAsync(SelectedSessionIdentity session, HugePumpkinAction action,
        DateTimeOffset now, CancellationToken ct);

    ValueTask<int?> DailyBuffAsync(CharacterId characterId, DateTimeOffset now, CancellationToken ct);
}

public interface IHugePumpkinPersistence
{
    ValueTask<int?> RemainingHpAsync(string season, CancellationToken ct);
    ValueTask RecordHitAsync(string season, DateOnly day, CharacterId characterId, int hp, CancellationToken ct);
    ValueTask<int?> DailyHpForParticipantAsync(string season, DateOnly day, CharacterId characterId, CancellationToken ct);
}
