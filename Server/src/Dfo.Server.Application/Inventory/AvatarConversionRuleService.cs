using System.Diagnostics.CodeAnalysis;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Application.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed class AvatarConversionRuleService(IAvatarConversionDefinitionSource content)
{
    internal readonly record struct Plan(AvatarConversionRejection Rejection, int OutputTemplateId = 0);

    public async ValueTask<Plan> PlanAsync(byte characterJob, AvatarConversionInput input, int seed, CancellationToken ct)
    {
        var job = CharacterJobFamilies.Resolve(characterJob);
        var single = input.Mode == 1;
        string? equipmentType = null;
        foreach (var material in input.Materials)
        {
            var definition = await content.FindItemAsync(material.TemplateId, ct).ConfigureAwait(false);
            if (definition is null || !definition.Untradeable || !definition.ConversionEnabled
                || !definition.Avatar.Permanent || !definition.Avatar.Jobs.Allows(job)
                || definition.Avatar.Grade != (single ? 3 : 2) || single && definition.IsClone
                || equipmentType is not null && definition.Avatar.EquipmentType != equipmentType)
                return new(AvatarConversionRejection.InvalidMaterial);
            equipmentType = definition.Avatar.EquipmentType;
        }

        if (equipmentType is null || content.FindPart(job, equipmentType) is not { } part)
            return new(AvatarConversionRejection.UnsupportedContent);
        var preview = await content.FindItemAsync(part.CloneTemplateId, ct).ConfigureAwait(false);
        if (!ValidOutput(preview, clone: true)) return new(AvatarConversionRejection.UnsupportedContent);
        if (!SupportsAbility(preview.Avatar, input.Ability)) return new(AvatarConversionRejection.InvalidAbility);
        if (single) return new(AvatarConversionRejection.None, part.CloneTemplateId);

        if (part.Rare.IsDefaultOrEmpty || part.Rare.Any(entry => entry.Weight <= 0))
            return new(AvatarConversionRejection.UnsupportedContent);
        foreach (var entry in part.Rare)
        {
            var candidate = await content.FindItemAsync(entry.ItemId, ct).ConfigureAwait(false);
            if (!ValidOutput(candidate, clone: false)) return new(AvatarConversionRejection.UnsupportedContent);
            if (!SupportsAbility(candidate.Avatar, input.Ability)) return new(AvatarConversionRejection.InvalidAbility);
        }
        return new(AvatarConversionRejection.None, Pick(part, seed));

        bool ValidOutput([NotNullWhen(true)] AvatarConversionItem? item, bool clone) => item is not null && item.IsClone == clone
            && (clone ? item.Untradeable : item.Free) && item.Avatar.Permanent && item.Avatar.Grade == part.Grade
            && item.Avatar.EquipmentType == equipmentType && item.Avatar.Jobs.Allows(job);
    }

    private static bool SupportsAbility(AvatarCompoundItemDefinition item, int ability) =>
        item.Abilities.IsEmpty ? ability == 0 : item.Abilities.Contains(ability);

    private static int Pick(AvatarConversionPart part, int seed)
    {
        var roll = new Random(seed).NextInt64(part.Rare.Sum(entry => (long)entry.Weight));
        foreach (var item in part.Rare)
        {
            roll -= item.Weight;
            if (roll < 0) return item.ItemId;
        }
        throw new InvalidDataException("Avatar conversion weights did not select a template.");
    }
}
