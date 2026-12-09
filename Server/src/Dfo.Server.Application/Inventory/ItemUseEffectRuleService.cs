using System.Collections.Frozen;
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

    private static readonly FrozenSet<string> OrdinaryItemTags = new[]
    {
        "[name]", "[name2]", "[explain]", "[flavor text]", "[grade]", "[attach type]", "[rarity]",
        "[weight]", "[usable job]", "[minimum level]", "[stack limit]", "[icon]", "[field image]", "[icon mark]",
        "[stackable type]", "[item group name]", "[item category]", "[price]", "[value]", "[creation rate]",
        "[move wav]", "[use wav]", "[cool time]", "[cooltime group]", "[cooltime maintenance]",
        "[effect maintenance]", "[stat change duration]", "[action usable place]", "[action usable dungeon]",
        "[impossible contents]", "[sub type]", "[expert type]", "[need material]", "[usable period]",
        "[daily purchase limit]", "[npc gift disallowance]", "[finish point price]",
    }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> ClientPotionEffectTags = new[]
    {
        "[hp recovery]", "[mp recovery]", "[active status recovery]", "[except status recovery]",
        "[stat change]", "[my status]", "[buff]", "[appendage group]", "[element attack posion]", "[summon apc]",
        "[change ultimate skill cutscene]",
    }.ToFrozenSet(StringComparer.Ordinal);

    public async ValueTask<ItemUseRule?> RuleForAsync(int itemId, CancellationToken ct)
    {
        var rule = await judgement.RuleForAsync(itemId, ct).ConfigureAwait(false);
        if (rule?.Action is "[love point coupon]" or "[upgrade wedding ring]" or "[repair coupon]" or "[repair equipment]"
            or "[class change]" or StackableActionDefinition.PartnerTeleportAction)
            rule = rule with { HasUnreadableDeclaration = true };
        // These tickets have dedicated settlement; ordinary use would only spend them.
        if (rule is not null && (itemId is 490002848 or AuraSkinSlotRuleService.ActionTicketItemId
            or QuestClearCouponRuleService.SideCouponItemId || ListedQuestClearTicketRuleService.IsTicket(itemId)))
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
        if (await RuleForAsync(itemId, ct).ConfigureAwait(false) is not { IsReadable: true } rule)
            return null;
        if (itemId == 24 || rule.Action == RentPointAction)
            return rule;
        if (rule.Action is not null || rule.SharedEffectSelector is not null)
            return null;
        if (rule.StackableType == "[disguise]")
            return TownDisguiseFor(rule) is not null ? rule : null;
        if (rule.ReinforcementPotion is not null)
            return rule;
        if (rule.StackableType == "[throw]")
            return rule.RootTags.Contains("[int data]") && rule.RootTags.All(tag =>
                OrdinaryItemTags.Contains(tag) || tag is "[int data]" or "[string data]") ? rule : null;
        if (rule.StackableType is not ("[waste]" or "[unlimited waste]" or "[waste instant item]"
            or "[town and dungeon]" or "[unlimited town and dungeon]" or "[expert town potion]"))
            return null;
        // Additional declarations can change which server settlement is needed, even on a potion.
        var hasExperienceEffect = rule.ExpBonusRate > 0 && rule.EffectDurationMilliseconds > 0;
        // A21 applies the original Remi's Touch recovery even though its PVF has no recovery tags.
        var isLegacyRemi = itemId == 8 && rule is { StackableType: "[waste]", IsConsumedOnUse: true };
        if (!hasExperienceEffect && !isLegacyRemi && !rule.RootTags.Any(ClientPotionEffectTags.Contains))
            return null;
        return rule.RootTags.All(tag => OrdinaryItemTags.Contains(tag) || ClientPotionEffectTags.Contains(tag)
            || hasExperienceEffect && tag is "[exp bonus rate]" or "[usable expired item]") ? rule : null;
    }

    private static ItemDisguiseDefinition? TownDisguiseFor(ItemUseRule rule) =>
        rule is { IsConsumedOnUse: true, StackableType: "[disguise]", Action: null, SharedEffectSelector: null,
            Disguise: { Appearance.ModelId: >= 0, DurationSeconds: > 0 } disguise }
        && rule.RootTags.All(tag => tag is "[int data]" or "[string data]" or "[disguise appendage]" ||
            OrdinaryItemTags.Contains(tag) && tag is not ("[effect maintenance]" or "[stat change duration]"))
            ? disguise : null;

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
        rule.StackableType == "[disguise]" ? null : judgement.CooldownFor(itemId, rule, useSessionCooldown);
    public ItemUsePlan Build(ItemUseRule? rule, BusinessSlot source, ItemReference item,
        ItemUseCandidate? character, int? currentPetUid, DateTimeOffset at, bool useSessionCooldown = false)
    {
        if (rule is null || !rule.IsReadable || item.Count <= 0 || !item.IsPile || source.Index != item.SlotIndex
            || item.Snapshot.Lifetime.IsExpired(at)
            || source.Space == BusinessInventorySpace.CreatureConsumable && item.ItemId != 24)
            return new(ItemUsability.NotAUsableItem, []);
        if (character is null) return new(ItemUsability.CharacterStateUnavailable, []);
        var disguise = TownDisguiseFor(rule);
        if (rule.StackableType == "[disguise]" && disguise is null)
            return new(ItemUsability.NotAUsableItem, []);
        if (disguise is not null && character.Place is not (ItemUsePlace.Village or ItemUsePlace.SeriaRoom))
            return new(ItemUsability.PlaceNotAllowed, []);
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
        if (disguise is not null)
            effects.Add(new StartTownDisguiseEffect(disguise.Appearance, TimeSpan.FromSeconds(disguise.DurationSeconds)));
        if (item.ItemId == 24) effects.Add(new AddPetStomachEffect(currentPetUid!.Value, 30));
        return new(ItemUsability.Allowed, effects.AsReadOnly());
    }
}
