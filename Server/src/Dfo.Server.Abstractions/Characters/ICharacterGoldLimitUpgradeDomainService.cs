using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Characters;

public enum GoldLimitUpgradeStatus
{
    NotAllowed,
    InsufficientGold,
    Upgraded,
}

public readonly record struct GoldLimitUpgradeResult(GoldLimitUpgradeStatus Status, byte Tier = 0, int GoldAfter = 0);

public interface ICharacterGoldLimitUpgradeDomainService
{
    ValueTask<GoldLimitUpgradeResult> UpgradeAsync(CharacterId characterId, byte tier, CancellationToken ct);
}
