using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.World.BossTower;

public interface IDailyBossTowerDomainService
{
    /// <summary>Records one eligible character's verified, uniquely claimed ordinary settlement.</summary>
    ValueTask RecordRecommendedClearAsync(AccountId account, CharacterId character, DungeonRunState run,
        int level, DateTimeOffset at, CancellationToken ct);

    /// <summary>Checks eligibility for the day's extra reward within the tower settlement transaction.</summary>
    ValueTask RewardTowerCompletionAsync(AccountId account, CharacterId character, TowerCompletion completion, CancellationToken ct);
}
