using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed class AvatarTreatmentRuleService(IAvatarTreatmentDefinitionSource content,
    IAvatarAppearanceDefinitionSource appearance)
{
    internal async ValueTask<(byte? Option, ushort? Color, IReadOnlyList<RecipeAmount> Costs)?> PlanAsync(
        int material, ItemSnapshot target, AvatarOptionSelection? selection, CancellationToken ct)
    {
        var definition = await content.GetTargetAsync(target.ItemId, ct).ConfigureAwait(false);
        if (definition is null) return null;
        if (selection is { Option: var option })
        {
            var box = await content.GetOptionMaterialAsync(material, ct).ConfigureAwait(false);
            if (box is null || !definition.Options.Contains(option) || target.Attribute == option
                || !(definition.Grade == box.Grade || box.IncludesNormal && definition.Grade == 1))
                return null;
            return (option, null, box.Costs);
        }

        var color = await content.GetDyeAsync(material, ct).ConfigureAwait(false);
        if (color is null || !definition.FirstColorEnabled || definition.Grade is not (1 or 2)
            || target.AvatarDetail!.Color1 == color || await appearance.IsCloneAsync(target.ItemId, ct).ConfigureAwait(false) != false)
            return null;
        return (null, color, []);
    }
}
