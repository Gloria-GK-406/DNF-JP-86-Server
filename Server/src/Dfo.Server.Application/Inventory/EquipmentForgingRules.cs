using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal static class EquipmentForgingRules
{
    public static EquipmentForgingDecision Decide(EquipmentForgingTable table,
        EquipmentDefinition equipment, byte oldLevel,
        int materialItemId, int roll, EquipmentForgingConsumable? consumable = null)
    {
        if (equipment.EquipmentType != "weapon")
            return new(EquipmentForgingRejection.NotWeapon);
        if (table.MaxLevel is <= 0 or > byte.MaxValue || table.Levels.Count < table.MaxLevel
            || equipment.Rarity < 0 || equipment.Rarity >= table.ItemWeightsByRarity.Count)
            return new(EquipmentForgingRejection.UnsupportedContent);
        if (consumable is EquipmentForgingConsumable.FixedTicket ticket)
        {
            if (ticket.TargetLevel <= 0 || ticket.TargetLevel > table.MaxLevel
                || ticket.SuccessPercent is < 0 or > 100)
                return new(EquipmentForgingRejection.UnsupportedContent);
            return Roll(materialItemId, 1, oldLevel, ticket.TargetLevel, ticket.SuccessPercent * 100,
                roll, EquipmentForgingCostKind.Ticket);
        }
        if (oldLevel >= table.MaxLevel)
            return new(EquipmentForgingRejection.MaxLevel);
        var row = table.Levels[oldLevel];
        if (row.TargetLevel != oldLevel + 1 || row.SuccessWeight is < 0 or > 10000)
            return new(EquipmentForgingRejection.UnsupportedContent);
        if (consumable is EquipmentForgingConsumable.PortableFurnace furnace)
        {
            if (equipment.MinimumLevel < furnace.MinimumLevel || equipment.MinimumLevel > furnace.MaximumLevel)
                return new(EquipmentForgingRejection.InvalidRequest);
            return Roll(materialItemId, 1, oldLevel, row.TargetLevel, row.SuccessWeight, roll,
                EquipmentForgingCostKind.PortableFurnace);
        }
        if (!table.MaterialsByGrade.TryGetValue(equipment.Grade, out var material)
            || !double.IsFinite(row.MaterialWeight) || row.MaterialWeight <= 0
            || material.ItemId <= 0 || material.BaseCount <= 0)
            return new(EquipmentForgingRejection.UnsupportedContent);
        if (materialItemId != material.ItemId)
            return new(EquipmentForgingRejection.MaterialUnavailable);
        var rarityWeight = table.ItemWeightsByRarity[equipment.Rarity];
        var rawCost = material.BaseCount * rarityWeight * row.MaterialWeight;
        if (!double.IsFinite(rawCost) || rawCost <= 0 || rawCost > int.MaxValue - 1)
            return new(EquipmentForgingRejection.UnsupportedContent);
        var count = Math.Max(1, (int)Math.Floor(rawCost + 0.0000001));
        return Roll(material.ItemId, count, oldLevel, row.TargetLevel, row.SuccessWeight, roll,
            EquipmentForgingCostKind.Material);
    }

    private static EquipmentForgingDecision Roll(int itemId, int count, byte oldLevel,
        int targetLevel, int successWeight, int roll, EquipmentForgingCostKind cost)
    {
        if (roll is < 0 or >= 10000)
            return new(EquipmentForgingRejection.InvalidRequest);
        var succeeded = roll < successWeight;
        return new(EquipmentForgingRejection.None, itemId, count, succeeded,
            succeeded ? checked((byte)targetLevel) : oldLevel, successWeight, roll, cost);
    }

    public static EquipmentForgingDecision DecideLuckyTicket(EquipmentForgingTable table, EquipmentDefinition equipment,
        byte oldLevel, int itemId, EquipmentLuckyUpgradeTicket ticket, Func<int, int> draw)
    {
        if (!ticket.AllowedRarities.Contains(equipment.Rarity))
            return new(EquipmentForgingRejection.InvalidRequest);
        if (oldLevel >= table.MaxLevel || !ticket.Levels.TryGetValue(oldLevel, out var weights))
            return new(EquipmentForgingRejection.MaxLevel);
        return Roll(itemId, 1, oldLevel, oldLevel + 1, weights.Increase * 100, draw(10_000),
            EquipmentForgingCostKind.Ticket);
    }

    public static EquipmentForgingDecision DecideRandomTicket(EquipmentForgingTable table,
        EquipmentDefinition equipment, byte sealFlag, int itemId,
        EquipmentForgingConsumable.RandomTicket ticket, Func<int, int> draw)
    {
        if (!ticket.Rarities.Contains(equipment.Rarity)
            || ticket.SealRestriction == 1 && sealFlag == 0 || ticket.SealRestriction == 2 && sealFlag != 0)
            return new(EquipmentForgingRejection.InvalidRequest);
        var total = ticket.Levels.Sum(entry => (long)entry.Weight);
        if (total is <= 0 or > int.MaxValue
            || ticket.Levels.Any(entry => entry.Level == 0 || entry.Level > table.MaxLevel || entry.Weight < 0))
            return new(EquipmentForgingRejection.UnsupportedContent);
        var roll = draw((int)total);
        if (roll < 0 || roll >= total)
            return new(EquipmentForgingRejection.InvalidRequest);
        long cumulative = 0;
        foreach (var entry in ticket.Levels)
        {
            cumulative += entry.Weight;
            if (roll < cumulative)
                return new(EquipmentForgingRejection.None, itemId, 1, true, entry.Level, 10_000,
                    roll, EquipmentForgingCostKind.Ticket);
        }
        throw new InvalidOperationException("Validated weighted forging ticket has no outcome.");
    }
}
