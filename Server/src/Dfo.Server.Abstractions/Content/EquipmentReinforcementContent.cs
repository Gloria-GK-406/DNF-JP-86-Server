using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Abstractions.Content;

/// <summary>One 19-column row from an A21 reinforcement or amplification upgrade table.</summary>
public sealed record EquipmentReinforcementRow(
    int TargetLevel,
    IReadOnlyList<double> Columns,
    int FailureThreshold,
    int PenaltyType,
    int PenaltyValue,
    int MaterialItemId,
    int MaterialCount);

/// <summary>Archive declarations used to plan, but not commit, an equipment upgrade.</summary>
public sealed record EquipmentReinforcementTable(
    IReadOnlyList<EquipmentReinforcementRow> Rows,
    IReadOnlyList<int> BaseGoldByEquipmentLevel,
    IReadOnlyList<double> CostWeightsByRarity,
    IReadOnlyList<double> CostWeightsByEquipmentType,
    IReadOnlyDictionary<int, double> CostWeightByCurrentLevel,
    IReadOnlyDictionary<int, int> DestroyLevelByRarity,
    IReadOnlyDictionary<int, int> MaxUpgradeLevelByRarity,
    EquipmentReinforcementDestroyBonusDefinition DestroyBonus,
    int NoticeLevel)
{
    public IReadOnlyList<double> MedalMaterialWeights { get; init; } = [];
    public IReadOnlyList<int> MedalRefunds { get; init; } = [];
}

/// <summary>Only explicitly declared rarity keys are present in these maps.</summary>
public sealed record EquipmentReinforcementDestroyBonusDefinition(
    int ItemId,
    int MinimumCorrectedGrade,
    int UpgradeLevelBase,
    IReadOnlyDictionary<int, double> WeightByRarity,
    IReadOnlyDictionary<int, int> GradeCorrectionByRarity);

public enum EquipmentReinforcementProtectionKind
{
    ResetToZero,
    RetainLevel,
}

/// <summary>Action declaration only; the caller must separately validate ownership and expiry.</summary>
public sealed record EquipmentReinforcementProtectionDefinition(
    EquipmentReinforcementProtectionKind Kind,
    int RetainedLevel);

public sealed record EquipmentUpgradeTicketDefinition(EquipmentUpgradeKind Kind, byte TargetLevel,
    int SuccessRatePercent, string ApplyMode, int ApplyValue)
{
    public IReadOnlyList<EquipmentUpgradeTicketLevel> RandomLevels { get; init; } = [];
    public IReadOnlyList<int> AllowedRarities { get; init; } = [];
    public IReadOnlySet<int>? AllowedTargetItemIds { get; init; }
    public (int Minimum, int Maximum)? AllowedEquipmentLevels { get; init; }
    public (int Minimum, int Maximum)? AllowedCurrentUpgradeLevels { get; init; }
    public int SlotRestriction { get; init; }
    public int SealRestriction { get; init; }
}
public sealed record EquipmentUpgradeTicketLevel(byte Level, int Weight);

public enum EquipmentLuckyUpgradeKind
{
    Reinforcement,
    Amplification,
    Forging,
}

public sealed record EquipmentLuckyUpgradeWeights(int Downgrade, int Retain, int Increase);

public sealed record EquipmentLuckyUpgradeTicket(EquipmentLuckyUpgradeKind Kind,
    IReadOnlyList<int> AllowedRarities, IReadOnlyDictionary<byte, EquipmentLuckyUpgradeWeights> Levels);

public sealed record EquipmentPortableUpgradeTool(int ItemId, EquipmentUpgradeKind Kind,
    int MinimumUpgradeLevel, int MaximumUpgradeLevel, int MinimumEquipmentLevel, int MaximumEquipmentLevel,
    int SuccessRateBonusWeight);

public interface IEquipmentReinforcementDefinitionSource
{
    ValueTask<EquipmentUpgradeTicketDefinition?> GetTicketAsync(int itemId, CancellationToken cancellationToken) =>
        ValueTask.FromResult<EquipmentUpgradeTicketDefinition?>(null);
    ValueTask<EquipmentLuckyUpgradeTicket?> GetLuckyTicketAsync(int itemId, CancellationToken cancellationToken) =>
        ValueTask.FromResult<EquipmentLuckyUpgradeTicket?>(null);
    ValueTask<EquipmentPortableUpgradeTool?> GetPortableToolAsync(int itemId, CancellationToken cancellationToken) =>
        ValueTask.FromResult<EquipmentPortableUpgradeTool?>(null);

    ValueTask<EquipmentReinforcementTable?> GetNormalTableAsync(CancellationToken cancellationToken);
    ValueTask<EquipmentReinforcementTable?> GetGuildMedalTableAsync(CancellationToken cancellationToken) =>
        ValueTask.FromResult<EquipmentReinforcementTable?>(null);

    ValueTask<EquipmentReinforcementTable?> GetAmplificationTableAsync(CancellationToken cancellationToken);

    ValueTask<EquipmentReinforcementProtectionDefinition?> GetProtectionAsync(
        int itemId, CancellationToken cancellationToken,
        EquipmentUpgradeKind kind = EquipmentUpgradeKind.Reinforcement);
}
