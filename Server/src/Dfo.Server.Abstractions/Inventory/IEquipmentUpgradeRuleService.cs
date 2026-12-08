using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Abstractions.Inventory;

public interface IEquipmentUpgradeRuleService
{
    ValueTask<EquipmentReinforcementQuote> QuoteReinforcementAsync(ItemSnapshot core, CancellationToken ct,
        EquipmentUpgradeKind kind = EquipmentUpgradeKind.Reinforcement, int? materialItemId = null,
        bool hasProtection = false);
    EquipmentReinforcementPayment PriceReinforcement(EquipmentReinforcementQuote quote,
        EquipmentUpgradeKind kind, ReinforcementContribution available);
    /// <summary>The archive table's <c>[notice]</c> level from which an upgrade is announced; null when none is declared.</summary>
    ValueTask<int?> NoticeLevelAsync(EquipmentUpgradeKind kind, CancellationToken ct) =>
        ValueTask.FromResult<int?>(null);
    ValueTask<EquipmentOutworldDecision> DecideOutworldAsync(EquipmentOutworldAction action,
        int equipmentItemId, byte amplifyType, byte upgradeLevel, int materialItemId,
        byte selectedOption, int seed, CancellationToken ct);
    ValueTask<EquipmentForgingDecision> DecideForgingAsync(int equipmentItemId,
        ushort durability, byte oldLevel, int materialItemId, Func<int, int> draw, CancellationToken ct,
        EquipmentForgingMode mode = EquipmentForgingMode.Ordinary, byte sealFlag = 0);
    /// <summary>Queries amplification admission without consuming assets.</summary>
    ValueTask<EquipmentAmplificationEligibility> CheckAmplificationAsync(ItemSnapshot core, CancellationToken ct);
}

public enum EquipmentAmplificationRejection
{
    None,
    UnsupportedContent,
    Forbidden,
    Sealed,
    UnidentifiedOption,
    NoOption,
    Durability,
}

public sealed record EquipmentAmplificationEligibility(EquipmentAmplificationRejection Rejection);
