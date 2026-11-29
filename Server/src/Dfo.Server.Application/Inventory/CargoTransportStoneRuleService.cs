using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed class CargoTransportStoneRuleService(ICargoTransportStoneDefinitionSource definitions,
    IEquipmentDefinitionSource equipmentDefinitions, ITownDefinitionSource towns)
{
    internal async ValueTask<bool> IsSeriaRoomAsync(TownAreaKey area, CancellationToken ct) =>
        (await towns.GetAsync(area.TownId, ct).ConfigureAwait(false))?.AreaAt(area.AreaId)?.Kind == TownAreaKind.Gate;

    internal CargoTransportStoneDefinition GetStone(int itemId, bool isPet)
    {
        if (definitions.Stone(itemId) is not { } stone || stone.Creature != isPet)
            throw new CargoTransportRejectedException(CargoTransportRefusal.StoneUnavailable);
        if (stone.HasMaterialRequirement)
            throw new CargoTransportRejectedException(CargoTransportRefusal.UnsupportedMaterials);
        return stone;
    }

    internal async ValueTask<int> EquipmentStoneCountAsync(CargoTransportStoneDefinition stone, ItemSnapshot target,
        CancellationToken ct)
    {
        if (target.Type != ItemTraits.Equipment || target.LegacyKind != 1
            || definitions.EquipmentRule(stone.Type) is not { } rule
            || await equipmentDefinitions.GetEquipmentAsync(target.ItemId, ct).ConfigureAwait(false) is not { } equipment
            || !CanStoreEquipment(stone, rule, equipment, target.ItemId))
            throw new CargoTransportRejectedException(CargoTransportRefusal.TargetMissing);

        var level = Math.Max(1, equipment.MinimumLevel);
        var levelWeight = rule.LevelWeights.Where(band => level >= band.Key && level - band.Key < 10)
            .Select(band => band.Value).FirstOrDefault();
        var rarityWeight = rule.RarityWeights.GetValueOrDefault(equipment.Rarity);
        if (levelWeight <= 0 || rarityWeight <= 0)
            throw new CargoTransportRejectedException(CargoTransportRefusal.TargetMissing);
        return checked(levelWeight * rarityWeight);
    }

    private static bool CanStoreEquipment(CargoTransportStoneDefinition stone, CargoTransportEquipmentRule rule,
        EquipmentDefinition equipment, int itemId) =>
        equipment.AttachType is "trade" or "sealing" or "sealing trade"
        && !equipment.ImpossibleContents.Contains("account cargo")
        && equipment.Rarity >= 0 && equipment.Rarity < stone.Rarities.Count && stone.Rarities[equipment.Rarity] == 1
        && rule.EquipmentTypes.Contains(equipment.EquipmentType)
        && (rule.IncludedItems.Count == 0 || rule.IncludedItems.Contains(itemId))
        && !rule.ExcludedItems.Contains(itemId)
        && !(rule.ExcludesGrowthEquipment && equipment.IsGrowthEquipment);
}
