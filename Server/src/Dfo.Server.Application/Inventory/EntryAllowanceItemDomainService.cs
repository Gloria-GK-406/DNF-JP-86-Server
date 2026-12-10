using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class EntryAllowanceItemRuleService(IStackableActionDefinitionSource actions) : IEntryAllowanceItemRuleService
{
    internal static bool IsEpicRoadTicket(int itemId) => itemId is 10157319 or 490002303 or 490003513;

    public bool Supports(int itemId) => itemId == 490002847;
    public ValueTask<StackableActionDefinition?> DefinitionAsync(int itemId, CancellationToken ct) =>
        Supports(itemId) ? actions.GetAsync(itemId, ct) : ValueTask.FromResult<StackableActionDefinition?>(null);

    public async ValueTask<StackableActionDefinition?> EpicRoadDefinitionAsync(int itemId, CancellationToken ct) =>
        IsEpicRoadTicket(itemId) && await actions.GetAsync(itemId, ct).ConfigureAwait(false) is
            { Action: StackableActionDefinition.AccountEntryAction, IsReadable: true, EntryIncrease: 1,
                EntryDungeonId: IEpicRoadDomainService.DungeonId } definition
            ? definition : null;

    public async ValueTask<StackableActionDefinition?> DimensionDefinitionAsync(int itemId, CancellationToken ct) =>
        itemId == 10158126 && await actions.GetAsync(itemId, ct).ConfigureAwait(false)
            is { Action: StackableActionDefinition.DimensionEntryAction, IsReadable: true, EntryIncrease: 1 } definition
            ? definition : null;
}
internal sealed class EntryAllowanceItemDomainService(IEntryAllowanceItemRuleService definitions,
    IItemUseEffectRuleService uses, ICharacterDomainService characters, ICharacterItemUseDomainService itemUse, IHerasDungeonDomainService heras, IHerasQuotaDomainService herasQuotas,
    IOpeningInventoryDomainService inventory, TimeProvider clock,
    IDimensionDungeonDomainService dimension, IEpicRoadAccessDomainService epicRoad) : IEntryAllowanceItemDomainService
{
    public bool Supports(int itemId) => definitions.Supports(itemId);

    public bool IsEpicRoadTicket(int itemId) => EntryAllowanceItemRuleService.IsEpicRoadTicket(itemId);

    public async ValueTask<OpeningInventoryReceipt> UseEpicRoadTicketAsync(SelectedSessionIdentity session, BusinessSlot source,
        DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        var item = await inventory.SourceAsync(session, source, at, ct).ConfigureAwait(false);
        if (await definitions.EpicRoadDefinitionAsync(item.ItemId, ct).ConfigureAwait(false) is not { } definition
            || await uses.RuleForAsync(item.ItemId, ct).ConfigureAwait(false) is not
                { Action: StackableActionDefinition.AccountEntryAction, IsReadable: true, IsConsumedOnUse: true } rule)
            throw new OpeningRejectedException(OpeningRejection.WrongItem, "Not a supported Epic Road ticket.");

        var facts = await itemUse.FactsAsync(session.CharacterId, uses.CooldownFor(item.ItemId, rule), at, ct).ConfigureAwait(false);
        var plan = uses.Build(rule, source, item, facts, null, at);
        if (plan.Status != ItemUsability.Allowed || facts!.Level < definition.MinimumLevel || facts.Level > definition.MaximumLevel
            || definition.ExpiresAtUnixSeconds > 0 && definition.ExpiresAtUnixSeconds <= at.ToUnixTimeSeconds()
            || plan.Effects.OfType<ConsumeFromContainerEffect>()
                .Count(x => x.Slot == source && x.ExpectedItemId == item.ItemId && x.Count == 1) != 1
            || !await epicRoad.TryAddEntryAsync(session.AccountId, at, ct).ConfigureAwait(false))
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Epic Road entry ticket is unavailable.");
        return (await inventory.ApplyAsync(session, plan.Effects, at, footprint, ct).ConfigureAwait(false)).Inventory;
    }

    public async ValueTask<OpeningInventoryReceipt> UseDimensionTicketAsync(SelectedSessionIdentity session, BusinessSlot source,
        DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        var item = await inventory.SourceAsync(session, source, at, ct).ConfigureAwait(false);
        if (await definitions.DimensionDefinitionAsync(item.ItemId, ct).ConfigureAwait(false) is not { } definition
            || await uses.RuleForAsync(item.ItemId, ct).ConfigureAwait(false)
                is not { Action: StackableActionDefinition.DimensionEntryAction, IsReadable: true, IsConsumedOnUse: true } rule)
            throw new OpeningRejectedException(OpeningRejection.WrongItem, "Not a supported dimension entry ticket.");

        var facts = await itemUse.FactsAsync(session.CharacterId, uses.CooldownFor(item.ItemId, rule), at, ct).ConfigureAwait(false);
        var plan = uses.Build(rule, source, item, facts, null, at);
        if (plan.Status != ItemUsability.Allowed)
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, $"Dimension entry ticket refused: {plan.Status}.");
        if (facts!.Level < definition.MinimumLevel || facts.Level > definition.MaximumLevel ||
            definition.ExpiresAtUnixSeconds > 0 && definition.ExpiresAtUnixSeconds <= at.ToUnixTimeSeconds())
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Dimension entry ticket level or expiration limit.");

        if (!await dimension.TryAddEntriesAsync(session.CharacterId, definition.EntryIncrease, at, ct).ConfigureAwait(false))
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Dimension entry allowance cannot increase.");
        return (await inventory.ApplyAsync(session, plan.Effects, at, footprint, ct).ConfigureAwait(false)).Inventory;
    }

    public async ValueTask<ItemUseApplication?> TryUseAsync(SelectedSessionIdentity session, BusinessSlot source, ItemReference item, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (!definitions.Supports(item.ItemId)) return null;
        ItemUseApplication Refuse(ItemUsability status) => new(status, item.ItemId, item.Count);
        var definition = await definitions.DefinitionAsync(item.ItemId, ct).ConfigureAwait(false);
        if (definition?.Action != "[add enter limit dungeonincount]") return Refuse(ItemUsability.NotAUsableItem);
        if (!definition.IsReadable || !heras.Supports(definition.EntryDungeonId) || definition.EntryIncrease != 1)
            return Refuse(ItemUsability.NotAUsableItem);
        var rule = await uses.RuleForAsync(item.ItemId, ct).ConfigureAwait(false);
        var at = clock.GetUtcNow();
        var facts = rule is null || !rule.IsReadable ? null : await itemUse.FactsAsync(session.CharacterId,
            uses.CooldownFor(item.ItemId, rule), at, ct).ConfigureAwait(false);
        var plan = uses.Build(rule, source, item, facts, null, at);
        if (plan.Status != ItemUsability.Allowed) return Refuse(plan.Status);
        if (plan.Effects.OfType<ConsumeFromContainerEffect>().Count(x => x.Slot == source && x.ExpectedItemId == item.ItemId && x.Count == 1) != 1)
            return Refuse(ItemUsability.NotAUsableItem);
        var progress = await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
        if (progress is null) return Refuse(ItemUsability.CharacterStateUnavailable);
        if (progress.Level < definition.MinimumLevel) return Refuse(ItemUsability.LevelTooLow);
        if (progress.Level > definition.MaximumLevel || definition.ExpiresAtUnixSeconds > 0 && definition.ExpiresAtUnixSeconds <= at.ToUnixTimeSeconds())
            return Refuse(ItemUsability.NotAUsableItem);
        var quota = await herasQuotas.ReadQuotaAtAsync(session.CharacterId, at, ct).ConfigureAwait(false);
        if (quota.Remaining >= byte.MaxValue) return Refuse(ItemUsability.NotAUsableItem);
        var settlement = await inventory.ApplyAsync(session,
            plan.Effects.Append(new AddDungeonEntryAllowanceEffect(definition.EntryDungeonId, 1, quota.Period, quota.Bonus, quota.Used)).ToArray(), at, footprint, ct).ConfigureAwait(false);
        var applied = settlement.Applied;
        var remaining = applied.Changes<ContainerConsumptionChange>().LastOrDefault(x => x.Slot == source)?.RemainingCount ?? item.Count;
        return new(ItemUsability.Allowed, item.ItemId, remaining, applied) { OpeningReceipt = settlement.Inventory };
    }
}
