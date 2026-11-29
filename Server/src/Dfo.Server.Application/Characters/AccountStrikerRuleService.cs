using Dfo.Server.Abstractions.Content;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Characters;

internal sealed class AccountStrikerRuleService(IAccountStrikerDefinitionSource definitions)
{
    public EligibleStrikerSkill? Resolve(CharacterSummary candidate, int skillId)
    {
        var career = CharacterCareer.FromPacked(candidate.Job, candidate.GrowType);
        var key = (Job: (int)career.Job, Grow: (int)career.GrowType);
        var definition = definitions.Load();
        if (definition.MaximumSelections != 1 || candidate.Level < definition.MinimumLevel
            || (career.Awakening == 0 && career.Job is not (9 or 10))
            || !definition.SkillScripts.TryGetValue((key.Job, key.Grow, skillId), out var scriptId))
            return null;

        return new(scriptId, definition.DefaultAvatars.GetValueOrDefault(key) ?? []);
    }

    public CharacterInventoryEntryState ProjectEquipment(CharacterInventoryEntryState inventory, EligibleStrikerSkill skill)
    {
        var equipment = inventory.Containers
            .Where(container => container.ContainerType == InventoryContainerType.Equipment)
            .SelectMany(container => container.Items)
            .Where(item => item.SlotIndex is >= 0 and <= 28 or 31)
            .ToDictionary(item => item.SlotIndex);
        for (var slot = 0; slot < skill.DefaultAvatars.Count; slot++)
        {
            var templateId = skill.DefaultAvatars[slot];
            if (templateId > 0 && !equipment.ContainsKey(slot))
                equipment.Add(slot, new(null, slot, StackableItemCore.Create(8, templateId, 0), ArrivingAvatar.Facts()));
        }

        // The support appearance never becomes a held item in the candidate's inventory.
        return inventory with
        {
            Containers = [new(InventoryContainerType.Equipment, 0, equipment.Values.OrderBy(item => item.SlotIndex).ToArray())],
        };
    }

    internal readonly record struct EligibleStrikerSkill(int ScriptId, IReadOnlyList<int> DefaultAvatars);
}
