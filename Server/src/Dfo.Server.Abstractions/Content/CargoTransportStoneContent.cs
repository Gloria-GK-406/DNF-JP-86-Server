namespace Dfo.Server.Abstractions.Content;

public sealed record CargoTransportStoneDefinition(bool Creature, int Type, IReadOnlyList<int> Rarities,
    bool HasMaterialRequirement);

public sealed record CargoTransportEquipmentRule(IReadOnlyDictionary<int, int> LevelWeights,
    IReadOnlySet<string> EquipmentTypes, IReadOnlyDictionary<int, int> RarityWeights,
    IReadOnlySet<int> IncludedItems, IReadOnlySet<int> ExcludedItems, bool ExcludesGrowthEquipment);

public interface ICargoTransportStoneDefinitionSource
{
    CargoTransportStoneDefinition? Stone(int itemId);
    CargoTransportEquipmentRule? EquipmentRule(int type);
}
