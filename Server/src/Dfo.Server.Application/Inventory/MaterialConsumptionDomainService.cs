using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.OnlineUsers;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class MaterialConsumptionDomainService(
    ISelectedSessionDomainService sessions,
    IBusinessInventorySlotDomainService slots, IMaterialConsumptionRuleService rules, IItemLifecycleDomainService lifecycle,
    Dfo.Server.Abstractions.DomainEvents.IEventService events, IDungeonRunQueryDomainService runs) : IMaterialConsumptionDomainService
{
    public async ValueTask<MaterialConsumptionResult> ConsumeAsync(SelectedSessionIdentity session,
        IReadOnlyList<MaterialCost> costs, CancellationToken ct, MaterialConsumptionPurpose purpose = MaterialConsumptionPurpose.General)
    {
        if (!sessions.IsInWorld(session))
            return new("NoSession", []);
        if (!rules.IsValidRequest(costs)) return new("InvalidRequest", []);

        // Validate every source before staging any debit; the command owns their transaction.
        var pending = new List<(MaterialCost Cost, BoundInventorySlot Bound, ItemReference Item)>();
        foreach (var cost in costs)
        {
            if (!(cost.Slot.Space.IsCarriedItemSpace() || cost.Slot.Space == BusinessInventorySpace.SharedMaterial))
                return new("InvalidLocation", []);
            var bound = slots.Find(session.CharacterId, cost.Slot);
            var item = bound is null ? null : await bound.Container.GetAsync(bound.Slot.Index, ct);
            if (item is null || !rules.IsConsumable(item, cost.ItemId)) return new("InvalidMaterial", []);
            if (item.Count < cost.Count) return new("InsufficientBalance", []);
            pending.Add((cost, bound!, item));
        }
        var debits = new List<MaterialDebit>();
        foreach (var (cost, bound, item) in pending)
        {
            var remaining = await ItemContainerOperations.ConsumeAsync(bound.Container, item, cost.Count, lifecycle, ct);
            debits.Add(new(cost, remaining == 0 ? null : (item.Snapshot with { Count = remaining }).ToCore()));
            await events.EnqueueAsync(new Dfo.Server.Abstractions.Achievements.MaterialConsumed(session.CharacterId, cost.ItemId, cost.Count), ct);
        }
        if (purpose == MaterialConsumptionPurpose.Skill
            && debits.Any(x => x.Cost is
                { ItemId: 3037, Slot.Space: BusinessInventorySpace.Material or BusinessInventorySpace.SharedMaterial })
            && runs.Find(session.CharacterId) is { Layout.IsPractice: false, ClearOpen: false, IsSettled: false })
            await events.EnqueueAsync(new ColorlessSkillCostPaid(session.CharacterId), ct).ConfigureAwait(false);
        return new(null, debits);
    }
}
