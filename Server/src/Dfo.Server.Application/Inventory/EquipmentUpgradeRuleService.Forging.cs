using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed partial class EquipmentUpgradeRuleService
{
    public async ValueTask<EquipmentForgingDecision> DecideForgingAsync(int equipmentItemId,
        ushort durability, byte oldLevel, int materialItemId, Func<int, int> draw,
        CancellationToken ct, bool randomTicket = false, byte sealFlag = 0)
    {
        var definition = await equipmentDefinitions.GetEquipmentAsync(equipmentItemId, ct)
            .ConfigureAwait(false);
        if (definition is null)
            return new(EquipmentForgingRejection.UnsupportedContent);
        if (definition.EquipmentType != "weapon")
            return new(EquipmentForgingRejection.NotWeapon);
        if (definition.MaxDurability is { } maximum && durability != maximum)
            return new(EquipmentForgingRejection.Durability);
        var table = await forgingContent.GetAsync(ct).ConfigureAwait(false);
        if (table is null)
            return new(EquipmentForgingRejection.UnsupportedContent);
        var consumable = await forgingContent.GetConsumableAsync(materialItemId, ct).ConfigureAwait(false);
        if (randomTicket)
            return consumable is EquipmentForgingConsumable.RandomTicket weighted
                ? EquipmentForgingRules.DecideRandomTicket(table, definition, sealFlag, materialItemId, weighted, draw)
                : new(EquipmentForgingRejection.UnsupportedContent);
        if (consumable is EquipmentForgingConsumable.RandomTicket)
            return new(EquipmentForgingRejection.MaterialUnavailable);
        return EquipmentForgingRules.Decide(table, definition, oldLevel, materialItemId, draw(10_000), consumable);
    }
}
