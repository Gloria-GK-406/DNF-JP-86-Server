using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.World.BossTower;

public sealed record DailyBossTowerTicketProgress(int Clears, int ClaimedFlags)
{
    public const int EventId = 2295;
}
public sealed record DailyBossTowerTicketProgressChanged(CharacterId CharacterId) : IDomainEvent;

public interface IDailyBossTowerDomainService
{
    ValueTask<DailyBossTowerTicketProgress?> ReadTicketProgressAsync(CharacterId character, DateTimeOffset at, CancellationToken ct);
    ValueTask<ItemDeliveryReceipt?> ClaimTicketAsync(AccountId account, CharacterId character, uint tier,
        DateTimeOffset at, CancellationToken ct);

    /// <summary>Records one eligible character's verified, uniquely claimed ordinary settlement.</summary>
    ValueTask RecordRecommendedClearAsync(AccountId account, CharacterId character, DungeonRunState run,
        int level, DateTimeOffset at, CancellationToken ct);

    /// <summary>Checks eligibility for the day's extra reward within the tower settlement transaction.</summary>
    ValueTask RewardTowerCompletionAsync(AccountId account, CharacterId character, TowerCompletion completion, CancellationToken ct);
}
