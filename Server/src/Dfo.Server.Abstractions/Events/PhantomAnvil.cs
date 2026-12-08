using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public sealed record PhantomAnvilTier(int HammerCost, int FailureWeight, ItemDeliveryGrant SuccessReward, int FailureRefund);

public sealed record PhantomAnvilCatalog(IReadOnlyDictionary<QuestJobRequirement, IReadOnlyList<int>> Weapons,
    IReadOnlyList<PhantomAnvilTier> Tiers, bool HasNpc);

public interface IPhantomAnvilContentSource
{
    PhantomAnvilCatalog Load();
}

public interface IPhantomAnvilProgress
{
    ValueTask<int?> ReadAsync(AccountId account, string season, string key, CancellationToken ct);
    ValueTask<bool> TryRecordAsync(AccountId account, string season, string key, int value, CancellationToken ct);
}

public enum PhantomAnvilAction { View, Weapon, Daily, Upgrade, NativeWeapon, NativeDaily }

public static class PhantomAnvilClient
{
    public const int EventId = 234;
    public const int TeleportItemId = 490000661;
    public const byte TownId = 2;
    public const byte AreaId = 2;
}

public sealed record PhantomAnvilClaimState(bool WeaponClaimed, bool DailyClaimed, byte MaximumLevel);

public enum PhantomAnvilOutcome
{
    Closed, NotInTown, ChooseWeapon, WeaponGranted, AlreadyClaimed, DailyGranted, WeaponUnavailable,
    WeaponLocked, Maximum, Quote, StaleQuote, InsufficientHammers, Succeeded, Failed,
}

public sealed record PhantomAnvilResult(PhantomAnvilOutcome Outcome, int Level = 0, int Hammers = 0,
    int Cost = 0, int FailureWeight = 0, IReadOnlyList<int>? WeaponChoices = null, ItemDeliveryGrant? Mailed = null,
    IReadOnlyList<MaterialDebit>? Debits = null, BusinessSlot? EquipmentSlot = null, ItemSnapshot? Equipment = null);

public interface IPhantomAnvilDomainService
{
    bool Enabled { get; }
    ValueTask<PhantomAnvilClaimState?> ClaimStateAsync(AccountId account, DateTimeOffset at, CancellationToken ct);
    ValueTask<bool> OwnsWeaponAsync(AccountId account, ItemIdentity? uid, CancellationToken ct);
    ValueTask<CharacterPositionState?> TeleportDestinationAsync(int itemId, int npcId, byte townId,
        DateTimeOffset at, CancellationToken ct);
    ValueTask<PhantomAnvilResult> ReinforceAtNpcAsync(SelectedSessionIdentity session, BusinessSlot target,
        BusinessSlot material, int currentLevel, CancellationToken ct);
    ValueTask<PhantomAnvilResult> UseAsync(SelectedSessionIdentity session, PhantomAnvilAction action,
        int argument, CancellationToken ct);
}
