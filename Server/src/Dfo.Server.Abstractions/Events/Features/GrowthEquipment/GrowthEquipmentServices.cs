using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public enum GrowthEquipmentAction { Claim, Reinforce, MakePermanent }
public enum GrowthEquipmentParticipation { Unclaimed, Restricted, Registered }

public sealed record GrowthEquipmentProgress(CharacterId Character, int ItemUid, int Points,
    int Day, int DailyClears, bool Reinforced, bool Permanent);

public sealed record GrowthEquipmentState(GrowthEquipmentParticipation Participation, int Points, int DailyClears,
    bool Reinforced, bool Permanent);

public sealed record GrowthEquipmentResult(bool Succeeded, ItemDeliveryReceipt? Delivery = null,
    BusinessSlot? Slot = null, ItemSnapshot? UpdatedItem = null, bool ReplacedTemplate = false);

public interface IGrowthEquipmentDomainService
{
    ValueTask<GrowthEquipmentState?> StateAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask<GrowthEquipmentResult> ActAsync(SelectedSessionIdentity session, GrowthEquipmentAction action,
        DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> RecordClearAsync(AccountId account, CharacterId character, DungeonRunState run,
        int level, DateTimeOffset now, CancellationToken ct);
}

public interface IGrowthEquipmentPersistence
{
    ValueTask<bool> HasProgressAsync(string season, CancellationToken ct);
    ValueTask<GrowthEquipmentProgress?> FindAsync(string season, AccountId account, CancellationToken ct);
    ValueTask AddAsync(string season, AccountId account, GrowthEquipmentProgress progress, CancellationToken ct);
    ValueTask UpdateAsync(string season, AccountId account, GrowthEquipmentProgress progress, CancellationToken ct);
    ValueTask<bool> TryRecordRunAsync(int eventId, string season, AccountId account, Guid run, CancellationToken ct);
}
