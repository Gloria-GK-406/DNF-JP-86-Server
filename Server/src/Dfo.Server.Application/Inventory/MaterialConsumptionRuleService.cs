using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed class MaterialConsumptionRuleService : IMaterialConsumptionRuleService
{
    private static readonly int ColorlessCubeItemId = AccountMaterialCatalog.Definitions
        .Single(x => x.Kind == AccountMaterialKind.ClearCube).ItemId;

    public bool IsValidRequest(IReadOnlyList<MaterialCost> costs) =>
        costs.Count > 0 && costs.All(x => x.Count > 0 && x.ItemId > 0)
        && costs.Select(x => x.Slot).Distinct().Count() == costs.Count;

    public bool IsConsumable(ItemReference item, int expectedItemId) =>
        item.ItemId == expectedItemId && item.IsPile
        && item.IsPile && item.Snapshot.EquipmentLockId == 0;

    public bool IsColorlessSkillCost(MaterialCost cost) =>
        cost.ItemId == ColorlessCubeItemId && cost.Count > 0
        && cost.Slot.Space is BusinessInventorySpace.Material or BusinessInventorySpace.SharedMaterial;
}
