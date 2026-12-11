using System.Collections.Frozen;
using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Inventory;
using static Dfo.Server.Infrastructure.Content.PvfEquipmentReinforcementDefinitionSource;

namespace Dfo.Server.Infrastructure.Content;

/// <summary>The Phoenix upgrade tool replaces the level of a phoenix weapon within the range its script names.</summary>
internal sealed class PvfPhoenixWeaponUpgradeTicketReader : IPvfUpgradeTicketReader
{
    public int ItemId => 10005169;

    public EquipmentUpgradeTicketDefinition? Read(PvfArchive archive, string path, IReadOnlyList<PvfSection> sections)
    {
        var action = PvfSections.Single(sections, Fields.ActionTypeField, PvfRepeats.AsUndeclared, path);
        if (action?.Values is not { Count: 3 } values || !TryName(archive, values[0], out var actionName)
            || actionName != "portable upgrade" || !TryInt(values[1], out var minimum) || minimum is < 0 or > 30
            || !TryInt(values[2], out var maximum) || maximum < minimum || maximum > 30)
            return null;
        var index = sections.ToList().IndexOf(action);
        if (index + 1 >= sections.Count || sections[index + 1] is not { Name: "[/action type]", Values.Count: 0 }
            || PvfSections.Single(sections, PortableItemLevels, PvfRepeats.AsUndeclared, path)?.Values is not { Count: 2 } levels
            || !TryInt(levels[0], out var minimumEquipment) || minimumEquipment < 1
            || !TryInt(levels[1], out var maximumEquipment) || maximumEquipment < minimumEquipment)
            return null;
        var weapons = PvfPhoenixWeaponDefinitionSource.ReadWeaponTemplates(archive);
        if (weapons.Count == 0 || weapons.Any(id => id <= 0)) return null;

        // The Phoenix item describes a replacement level. Its original distribution is undocumented.
        return new(EquipmentUpgradeKind.Reinforcement, 0, 100, "random", -1)
        {
            RandomLevels = Array.AsReadOnly(Enumerable.Range(minimum + 1, maximum - minimum + 1)
                .Select(level => new EquipmentUpgradeTicketLevel((byte)level, 1)).ToArray()),
            AllowedRarities = Rarities.Values.Order().ToArray(),
            AllowedTargetItemIds = weapons.ToFrozenSet(),
            AllowedEquipmentLevels = (minimumEquipment, maximumEquipment),
            AllowedCurrentUpgradeLevels = (minimum, maximum),
            SlotRestriction = 1,
        };
    }
}
