using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

/// <summary>The growth reinforcement coupon reinforces only the registered growth weapon, within its own period.</summary>
internal sealed class GrowthEquipmentReinforcement(IGrowthEquipmentDomainService growth) : IEquipmentReinforcementParticipant
{
    public ValueTask<bool> AcceptsMaterialAsync(EquipmentReinforcementAttempt attempt, ItemSnapshot material, DateTimeOffset at,
        CancellationToken ct) =>
        material.ItemId != GrowthEquipmentRuleService.ReinforcementCoupon
            ? ValueTask.FromResult(true)
            : growth.CanUseReinforcementCouponAsync(attempt.Session, attempt.TargetItem, material.Lifetime, at, ct);
}
