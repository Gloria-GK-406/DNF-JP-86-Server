namespace Dfo.Server.Abstractions.Content;

/// <summary>One target forging level from A21 upgrade_separate.etc.</summary>
public sealed record EquipmentForgingLevel(int TargetLevel, int SuccessWeight, double MaterialWeight);

public sealed record EquipmentForgingMaterial(int ItemId, int BaseCount);

public sealed record EquipmentForgingTable(
    int MaxLevel,
    IReadOnlyList<EquipmentForgingLevel> Levels,
    IReadOnlyDictionary<int, EquipmentForgingMaterial> MaterialsByGrade,
    IReadOnlyList<double> ItemWeightsByRarity);

public abstract record EquipmentForgingConsumable
{
    public sealed record FixedTicket(int TargetLevel, int SuccessPercent,
        IReadOnlySet<int>? AllowedTargetItemIds = null) : EquipmentForgingConsumable;
    public sealed record PortableFurnace(int MinimumLevel, int MaximumLevel) : EquipmentForgingConsumable;
    public sealed record RandomTicket(IReadOnlyList<EquipmentUpgradeTicketLevel> Levels,
        IReadOnlyList<int> Rarities, int SealRestriction) : EquipmentForgingConsumable;
}

public interface IEquipmentForgingContentSource
{
    ValueTask<EquipmentForgingTable?> GetAsync(CancellationToken cancellationToken);

    ValueTask<EquipmentForgingConsumable?> GetConsumableAsync(int itemId, CancellationToken cancellationToken) =>
        ValueTask.FromResult<EquipmentForgingConsumable?>(null);
}
