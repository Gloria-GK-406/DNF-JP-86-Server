using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public enum GrowthEquipmentAction { Claim, Reinforce, MakePermanent }
public enum GrowthEquipmentParticipation { Unclaimed, Restricted, Registered }

// ItemUid is absent while the mailed selection box is awaiting a weapon choice.
// Reinforced and Permanent record reward claims, including claims settled directly by older builds.
public sealed record GrowthEquipmentProgress(CharacterId Character, ItemIdentity? ItemUid, int Points,
    int Day, int DailyClears, bool Reinforced, bool Permanent);

public sealed record GrowthEquipmentState(GrowthEquipmentParticipation Participation, int Points, int DailyClears,
    bool Reinforced, bool Permanent);

public sealed record GrowthEquipmentBoxOpening(string SeasonId, int Deadline, DateTimeOffset At);

public interface IGrowthEquipmentDomainService
{
    ValueTask<GrowthEquipmentState?> StateAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> ActAsync(SelectedSessionIdentity session, GrowthEquipmentAction action,
        DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> CanUseReinforcementCouponAsync(SelectedSessionIdentity session, ItemSnapshot weapon,
        ItemLifetime couponLifetime, DateTimeOffset now, CancellationToken ct);
    ValueTask<OpeningInventoryReceipt> UsePermanentCouponAsync(SelectedSessionIdentity session, BusinessSlot sourceSlot,
        BusinessSlot targetSlot, DateTimeOffset now, CancellationToken ct);
    ValueTask<GrowthEquipmentBoxOpening> PrepareBoxOpeningAsync(SelectedSessionIdentity session, ItemLifetime lifetime, DateTimeOffset now, CancellationToken ct);
    ValueTask RegisterOpenedWeaponAsync(SelectedSessionIdentity session, GrowthEquipmentBoxOpening opening, ItemSnapshot weapon, CancellationToken ct);
    ValueTask RecordLoginAsync(AccountId account, CharacterId character, DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> RecordLevelGainAsync(AccountId account, CharacterId character, int levels, DateTimeOffset now,
        CancellationToken ct);
    ValueTask<bool> RecordClearAsync(AccountId account, CharacterId character, DungeonRunState run,
        int level, DateTimeOffset now, CancellationToken ct);
}

public interface IGrowthEquipmentPersistence
{
    ValueTask<bool> HasProgressAsync(string season, CancellationToken ct);
    ValueTask<GrowthEquipmentProgress?> FindAsync(string season, AccountId account, CancellationToken ct);
    ValueTask AddAsync(string season, AccountId account, GrowthEquipmentProgress progress, CancellationToken ct);
    ValueTask<bool> TryBindWeaponAsync(string season, AccountId account, CharacterId character, ItemIdentity weapon, CancellationToken ct);
    ValueTask UpdateAsync(string season, AccountId account, GrowthEquipmentProgress progress, CancellationToken ct);
}
