namespace Dfo.Server.Abstractions.Content;

public sealed record EquipmentSynthesizerTemplate(int ItemId, int Rarity, bool Legacy, int Level,
    string Group, int CreationRate);

public sealed record EquipmentSynthesizerContent(int MaximumLevel, int MaximumBonus,
    IReadOnlyDictionary<int, EquipmentSynthesizerTemplate> Items);

public interface IEquipmentSynthesizerDefinitionSource
{
    EquipmentSynthesizerContent Load();
}
