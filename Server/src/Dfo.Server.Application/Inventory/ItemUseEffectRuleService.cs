using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Quests;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Guilds;

namespace Dfo.Server.Application.Inventory;

internal sealed class ItemUseEffectRuleService(IItemUseRuleService judgement, IStackableActionDefinitionSource stackableActions) : IItemUseEffectRuleService
{
    internal const string RentPointAction = "[rent point]";

    public async ValueTask<ItemUseRule?> RuleForAsync(int itemId, CancellationToken ct)
    {
        var rule = await judgement.RuleForAsync(itemId, ct).ConfigureAwait(false);
        if (rule?.Action is "[love point coupon]" or "[upgrade wedding ring]" or "[repair coupon]" or "[repair equipment]"
            or "[class change]" or StackableActionDefinition.PartnerTeleportAction)
            rule = rule with { HasUnreadableDeclaration = true };
        // These tickets have dedicated settlement; ordinary use would only spend them.
        if (rule is not null && (itemId is 490002848 or AuraSkinSlotRuleService.ActionTicketItemId
            or QuestClearCouponRuleService.SideCouponItemId || AbyssQuestClearTicketRuleService.IsTicket(itemId)))
            rule = rule with { HasUnreadableDeclaration = true };
        return rule;
    }

    public async ValueTask<ItemUseRule?> LuckyStarActionRuleAsync(int itemId, CancellationToken ct) =>
        itemId == 10002998 && await RuleForAsync(itemId, ct).ConfigureAwait(false) is { Action: RentPointAction } rule
            ? rule : null;

    public async ValueTask<ItemUseRule?> OrdinaryUseRuleAsync(int itemId, CancellationToken ct)
    {
        if (itemId is GuildDungeonExtensionTicket.ItemId or CharacterRenameRuleService.MallCard)
            return null;
        var rule = await RuleForAsync(itemId, ct).ConfigureAwait(false);
        var isLostLandAction = rule is { AllowedDungeonIds: [4000], Action: "[move map]" or "[riding]" };
        return isLostLandAction || rule?.StackableType == "[teleport potion]"
            || rule?.Action is GuildDungeonExtensionTicket.Action or "[add fatigue]" or "[random recovery fatigue]"
                or CharacterRenameRuleService.CardAction
            ? null : rule;
    }

    public async ValueTask<ItemUseRule?> GuildExtensionActionRuleAsync(int itemId, CancellationToken ct) =>
        itemId == GuildDungeonExtensionTicket.ItemId
        && await RuleForAsync(itemId, ct).ConfigureAwait(false) is { Action: GuildDungeonExtensionTicket.Action } rule
            ? rule : null;

    public async ValueTask<int?> GuildExtensionCostAsync(int itemId, BusinessSlot source, ItemUsePlan plan, CancellationToken ct)
    {
        var action = await stackableActions.GetAsync(itemId, ct).ConfigureAwait(false);
        return action is { Action: GuildDungeonExtensionTicket.Action, IsReadable: true, GuildDungeonExtensionCost: > 0 }
            && plan.Effects.Any(effect => effect is ConsumeFromContainerEffect { Count: 1 } consume
                && consume.Slot == source && consume.ExpectedItemId == itemId)
            ? action.GuildDungeonExtensionCost : null;
    }

    public ItemCooldownPolicy? CooldownFor(int itemId, ItemUseRule rule, bool useSessionCooldown = false) =>
        judgement.CooldownFor(itemId, rule, useSessionCooldown);
    public ItemUsePlan Build(ItemUseRule? rule, BusinessSlot source, ItemReference item,
        ItemUseCandidate? character, int? currentPetUid, DateTimeOffset at, bool useSessionCooldown = false)
    {
        if (rule is null || !rule.IsReadable || item.Count <= 0 || !item.IsPile || source.Index != item.SlotIndex
            || item.Snapshot.Lifetime.IsExpired(at)
            || source.Space == BusinessInventorySpace.CreatureConsumable && item.ItemId != 24)
            return new(ItemUsability.NotAUsableItem, []);
        if (character is null) return new(ItemUsability.CharacterStateUnavailable, []);
        var verdict = judgement.Judge(rule, character);
        if (verdict != ItemUsability.Allowed) return new(verdict, []);
        if (item.ItemId == 24 && currentPetUid is null) return new(ItemUsability.PlaceNotAllowed, []);
        var effects = new List<DomainEffect>();
        if (rule.IsConsumedOnUse || item.ItemId == 24) effects.Add(new ConsumeFromContainerEffect(source, item.ItemId, 1));
        if (CooldownFor(item.ItemId, rule, useSessionCooldown) is { } cooldown)
            effects.Add(new StartItemCooldownEffect(item.ItemId, cooldown));
        if (rule.ExpBonusRate > 0 && rule.EffectDurationMilliseconds > 0)
            effects.Add(new StartSpiritPotionEffect(rule.ExpBonusRate, TimeSpan.FromMilliseconds(rule.EffectDurationMilliseconds)));
        if (rule.ReinforcementPotion is not null)
            effects.Add(new StartReinforcementPotionEffect(item.ItemId, TimeSpan.FromMilliseconds(rule.EffectDurationMilliseconds)));
        if (item.ItemId == 24) effects.Add(new AddPetStomachEffect(currentPetUid!.Value, 30));
        return new(ItemUsability.Allowed, effects.AsReadOnly());
    }
}
