using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed partial class EquipmentUpgradeRuleService
{
    private async ValueTask<EquipmentReinforcementQuote> QuoteLuckyTicketAsync(ItemSnapshot core,
        int itemId, CancellationToken ct)
    {
        var ticket = await definitions.GetLuckyTicketAsync(itemId, ct).ConfigureAwait(false);
        if (ticket is null || ticket.Kind is not (EquipmentLuckyUpgradeKind.Reinforcement or EquipmentLuckyUpgradeKind.Amplification))
            return new(EquipmentReinforcementRejection.UnsupportedContent);
        if (!ticket.Levels.TryGetValue(core.ReinforcementLevel, out var weights))
            return new(EquipmentReinforcementRejection.CannotReinforce);
        var equipment = await equipmentDefinitions.GetEquipmentAsync(core.ItemId, ct).ConfigureAwait(false);
        if (equipment is null || WeightIndex(equipment.EquipmentType) is null or 1
            || equipment.ImpossibleContents.Contains("upgrade") || !ticket.AllowedRarities.Contains(equipment.Rarity))
            return new(EquipmentReinforcementRejection.CannotReinforce);
        if (equipment.MaxDurability is { } maximum && core.Durability != maximum)
            return new(EquipmentReinforcementRejection.Durability);
        var kind = EquipmentUpgradeKind.Reinforcement;
        if (ticket.Kind == EquipmentLuckyUpgradeKind.Amplification)
        {
            var eligibility = await CheckAmplificationAsync(core, ct).ConfigureAwait(false);
            if (eligibility.Rejection != EquipmentAmplificationRejection.None)
                return new(EquipmentReinforcementRejection.CannotReinforce);
            kind = EquipmentUpgradeKind.Amplification;
        }
        else if (core.AmplifyType != 0)
            return new(EquipmentReinforcementRejection.CannotReinforce);
        return new(EquipmentReinforcementRejection.None, new LuckyTicketRule(itemId, core.ReinforcementLevel, weights),
            IsTicket: true, ResolvedKind: kind);
    }

    private sealed class LuckyTicketRule(int itemId, byte level, EquipmentLuckyUpgradeWeights weights)
        : TicketRule(itemId, LuckyTarget(level), 100)
    {
        public override IEquipmentReinforcementRule ResolveRoll(int draw)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(draw);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(draw, RollUpperBound);
            if (draw < weights.Downgrade)
                return Applied(checked((byte)(level - 1)), EquipmentReinforcementOutcome.Downgraded);
            if (draw < weights.Downgrade + weights.Retain)
                return Applied(level, EquipmentReinforcementOutcome.Retained);
            return Applied(checked((byte)(level + 1)), EquipmentReinforcementOutcome.Succeeded);
        }

        private TicketRule Applied(byte target, EquipmentReinforcementOutcome outcome) =>
            new(MaterialItemId, LuckyTarget(target), RollUpperBound, outcome);
    }

    private static EquipmentUpgradeTicketDefinition LuckyTarget(byte level) =>
        new(EquipmentUpgradeKind.LuckyDeed, level, 100, "lucky", -1);
}
