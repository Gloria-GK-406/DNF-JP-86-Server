using System.Collections.Immutable;

namespace Dfo.Server.Abstractions.Content;

public sealed record AvatarConversionPart(string EquipmentType, int Grade, int CloneTemplateId,
    ImmutableArray<AvatarCompoundWeightedItem> Rare);

public sealed record AvatarConversionItem(AvatarCompoundItemDefinition Avatar, bool IsClone,
    bool Untradeable, bool Free, bool ConversionEnabled);

public interface IAvatarConversionDefinitionSource
{
    AvatarConversionPart? FindPart(QuestJobRequirement job, string equipmentType);
    ValueTask<AvatarConversionItem?> FindItemAsync(int templateId, CancellationToken ct);
}
