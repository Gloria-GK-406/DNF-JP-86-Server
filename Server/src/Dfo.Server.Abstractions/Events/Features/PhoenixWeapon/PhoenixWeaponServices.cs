using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public enum PhoenixWeaponAction { Status, Reinforce, MakePermanent, Exchange }

public sealed record PhoenixWeaponResult(string Text, BusinessSlot? Slot = null, ItemSnapshot? Item = null,
    bool ClearSlot = false);

public sealed record PhoenixWeaponPanel(bool Eligible, byte Level, byte[] Name, int DailyClears, int TotalClears,
    uint ClaimedLevels, uint ClaimedClears, PhoenixUpgradeRewardState UpgradeReward);

public enum PhoenixUpgradeRewardState : byte { Unavailable, Available, Claimed }

public enum PhoenixLevelRewardOutcome { Granted, AlreadyClaimed, Ineligible }

public sealed record PhoenixLevelRewardResult(PhoenixLevelRewardOutcome Outcome, PhoenixWeaponPanel? Panel);

public sealed record PhoenixLevelReward(int RequiredLevel, int ItemId);
public sealed record PhoenixClearReward(int RequiredClears, int ItemId);
public sealed record PhoenixPermanentResult(ItemSnapshot? Weapon = null, ItemSnapshot? RemainingVoucher = null);

public interface IPhoenixWeaponDefinitionSource
{
    const int TierCount = 7;
    const int ClearTierCount = 6;
    IReadOnlyList<PhoenixLevelReward> ReadLevels();
    IReadOnlyList<PhoenixClearReward> ReadClearRewards();
    PhoenixLevelReward? ReadUpgradeReward();
    int? ReadPermanentVoucher();
    bool HasWeaponPair(int temporaryTemplate);
}

public sealed record PhoenixStarterOpening(string SeasonId, int Template, int Deadline)
{
    public const int BoxItemId = 10005151;
}

public interface IPhoenixWeaponDomainService
{
    ValueTask SendStarterBoxOnEntryAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask<PhoenixStarterOpening> PrepareStarterOpeningAsync(SelectedSessionIdentity session, int template,
        DateTimeOffset now, CancellationToken ct);
    ValueTask RegisterStarterWeaponAsync(SelectedSessionIdentity session, PhoenixStarterOpening opening,
        ItemSnapshot weapon, DateTimeOffset now, CancellationToken ct);
    ValueTask<PhoenixWeaponPanel?> ReadPanelAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask<PhoenixLevelRewardResult> ClaimLevelAsync(SelectedSessionIdentity session, int tier, DateTimeOffset now, CancellationToken ct);
    ValueTask<PhoenixLevelRewardResult> ClaimClearAsync(SelectedSessionIdentity session, int tier, DateTimeOffset now, CancellationToken ct);
    ValueTask<PhoenixLevelRewardResult> ClaimUpgradeRewardAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    /// <summary>
    /// Makes the upgrade reward claimable when a committed reinforcement took the registered weapon to its level.
    /// Returns whether the reward became claimable now, so the panel must be refreshed.
    /// </summary>
    ValueTask<bool> RecordReinforcementAsync(EquipmentReinforced reinforced, CancellationToken ct);
    ValueTask<PhoenixPermanentResult> RedeemPermanentAsync(SelectedSessionIdentity session, BusinessSlot target,
        BusinessSlot voucher, DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> ExchangeRequiemAsync(SelectedSessionIdentity session, BusinessSlot target, DateTimeOffset now, CancellationToken ct);
    ValueTask<PhoenixWeaponResult> ActAsync(SelectedSessionIdentity session, PhoenixWeaponAction action,
        DateTimeOffset now, CancellationToken ct, byte targetReinforcement = 0);
    ValueTask RecordClearAsync(DungeonClearSettled clear, CancellationToken ct);
}

public sealed record PhoenixWeaponProgress(CharacterId Character, ItemIdentity WeaponIdentity, int TemporaryTemplate,
    int Clears, int Day, int DailyClears, int Reinforcements, bool Permanent, bool Exchanged);

public interface IPhoenixWeaponPersistence
{
    ValueTask<bool> HasProgressAsync(string season, CancellationToken ct);
    ValueTask<PhoenixWeaponProgress?> FindAsync(string season, AccountId account, CancellationToken ct);
    ValueTask SaveAsync(string season, AccountId account, PhoenixWeaponProgress progress, CancellationToken ct);
    ValueTask<CharacterId?> ReadStarterRecipientAsync(string season, AccountId account, CancellationToken ct);
    ValueTask<bool> TryRecordStarterAsync(string season, AccountId account, CharacterId recipient, CancellationToken ct);
    ValueTask<uint> ReadClaimedLevelsAsync(string season, AccountId account, CancellationToken ct);
    ValueTask<bool> TryClaimLevelAsync(string season, AccountId account, uint tierBit, CancellationToken ct);
    ValueTask<uint> ReadClaimedClearsAsync(string season, AccountId account, int day, CancellationToken ct);
    ValueTask<bool> TryClaimClearAsync(string season, AccountId account, int day, uint tierBit, CancellationToken ct);
    ValueTask<PhoenixUpgradeRewardState> ReadUpgradeRewardAsync(string season, AccountId account, CancellationToken ct);
    ValueTask<bool> TryAdvanceUpgradeRewardAsync(string season, AccountId account, PhoenixUpgradeRewardState state, CancellationToken ct);
    ValueTask<bool> TryRecordRunAsync(int eventId, string season, AccountId account, Guid run, CancellationToken ct);
}
