using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Characters;

internal sealed class CareerChangeRuleService(IPaidCareerChangeContentSource paid, IStackableActionDefinitionSource actions,
    IItemUseRuleService uses, ICharacterStatRuleService stats, IEquipmentWearRuleService equipment)
{
    public int? GoldCost(CharacterCareer before, int level, CharacterCareerChangeState history)
    {
        if (paid.Table is not { } table || before.Awakening != 0 || level < table.MinimumLevel
            || level > table.MaximumLevel || history.HighestLevel >= 50)
            return null;
        return table.Prices[Math.Min(history.PaidCount, table.Prices.Count - 1)];
    }

    public async ValueTask<bool> SupportsAsync(CharacterCareer career, CancellationToken ct)
    {
        if (career.Job is 9 or 10 || career.GrowType == 0 || career.Awakening > 2) return false;
        await stats.InitializeAsync(ct).ConfigureAwait(false);
        return stats.SupportedCareers.Contains(career);
    }

    public async ValueTask<(CareerChangeStatus? Refusal, CareerChangeMaterial? Material)> BookAsync(
        ItemReference item, CharacterCareer before, int level, DateTimeOffset at, CancellationToken ct)
    {
        // Other variants carry independent event, server-type, and per-target restrictions.
        if (item.ItemId is not (2660702 or 2660779)
            || await actions.GetAsync(item.ItemId, ct).ConfigureAwait(false)
                is not { Action: "[class change]", IsReadable: true, CareerChangeMaterial: { } material } definition
            || await uses.RuleForAsync(item.ItemId, ct).ConfigureAwait(false)
                is not { IsReadable: true, IsConsumedOnUse: true } rule
            || !item.IsPile || item.Snapshot.EquipmentLockId != 0)
            return (CareerChangeStatus.InvalidBook, null);
        if (item.Snapshot.Lifetime.IsExpired(at)) return (CareerChangeStatus.Expired, null);

        if (definition.ExpiresAtUnixSeconds > 0 && at.ToUnixTimeSeconds() >= definition.ExpiresAtUnixSeconds)
            return (CareerChangeStatus.Expired, null);
        if (level < definition.MinimumLevel || level > definition.MaximumLevel)
            return (CareerChangeStatus.Level, null);
        var candidate = new ItemUseCandidate(checked((byte)level), CharacterJobFamilies.Resolve(before.Job), ItemUsePlace.Village, false);
        return uses.Judge(rule, candidate) == ItemUsability.Allowed
            ? (null, material) : (CareerChangeStatus.InvalidBook, null);
    }

    public ValueTask<bool> IsSupportWeaponAsync(CharacterCareer career, ItemReference item, BusinessSlot weaponSlot,
        CancellationToken ct) =>
        equipment.MayCarryAsSupportWeaponAsync(career, item.ItemId, weaponSlot, ct);
}
