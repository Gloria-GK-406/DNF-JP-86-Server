using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Inventory;

public sealed record MonsterCardCompoundRate(int Upgrade, int Special);
public sealed record MonsterCardCompoundCandidate(int ItemId, int Weight);

public sealed record MonsterCardCompoundDefinition(
    IReadOnlyDictionary<int, MonsterCardCompoundRate> Rates,
    IReadOnlyDictionary<int, IReadOnlyList<MonsterCardCompoundCandidate>> Pools);

public interface IMonsterCardCompoundDefinitionSource
{
    ValueTask<MonsterCardCompoundDefinition?> GetCompoundDefinitionAsync(CancellationToken ct);
    ValueTask<int?> GetBinderTypeAsync(int itemId, CancellationToken ct);
    ValueTask<int?> GetMaterialRarityAsync(int itemId, CancellationToken ct);
}

public sealed record MonsterCardCompoundInput(BusinessSlot Binder, BusinessSlot First, BusinessSlot Second);

public sealed record MonsterCardCompoundReceipt(BusinessSlot Output, int ItemId,
    IReadOnlyList<InventorySlotEffectChange> Changes, DateTimeOffset PreparedAt);

public enum MonsterCardCompoundRejection { None, InvalidRequest, DifferentRarity }

public readonly record struct MonsterCardCompoundResult(MonsterCardCompoundReceipt? Receipt,
    MonsterCardCompoundRejection Rejection = MonsterCardCompoundRejection.None);

public interface IMonsterCardCompoundDomainService
{
    ValueTask<MonsterCardCompoundResult> CompoundAsync(SelectedSessionIdentity session, MonsterCardCompoundInput input,
        IEffectFootprintRecorder footprint, CancellationToken ct);
}
