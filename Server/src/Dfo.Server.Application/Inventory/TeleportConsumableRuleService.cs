using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed class TeleportConsumableRuleService(ITeleportConsumableDefinitionSource definitions,
    IItemUseRuleService judgement, ITownDefinitionSource towns, IEntryPlacementRuleService placement,
    PhantomAnvilRuleService phantomAnvil, IEventManagementDomainService events)
    : ITeleportConsumableRuleService
{
    public async ValueTask<TeleportConsumableRule?> RuleForAsync(int itemId, CancellationToken ct)
    {
        var destination = await definitions.GetAsync(itemId, ct).ConfigureAwait(false);
        var use = destination is null ? null : await judgement.RuleForAsync(itemId, ct).ConfigureAwait(false);
        return destination is not null && use is { IsReadable: true } ? new(destination, use) : null;
    }
    public async ValueTask<TeleportConsumablePlan> BuildAsync(TeleportConsumableRule rule, BusinessSlot source,
        ItemReference item, ItemUseCandidate facts, CharacterPositionState standing,
        byte townId, ChannelEntryIdentity channel, TownAreaKey sourceArea, DateTimeOffset at, CancellationToken ct)
    {
        var status = judgement.Judge(rule.Use, facts);
        if (status != ItemUsability.Allowed) return new(status, []);
        if (!item.IsPile || item.Count < 1 || source.Space is not (BusinessInventorySpace.Consumable or BusinessInventorySpace.QuickSlot)
            || !rule.Use.IsConsumedOnUse || item.Snapshot.EquipmentLockId != 0
            || item.Snapshot.Lifetime.IsExpired(at))
            return new(ItemUsability.NotAUsableItem, []);
        if (!rule.Destination.TownIds.Contains(townId)
            || !await placement.CanEnterTownAsync(channel, townId, ct).ConfigureAwait(false))
            return new(ItemUsability.PlaceNotAllowed, []);
        CharacterPositionState destination;
        var npcArrival = rule.Destination.NpcId is not null;
        if (npcArrival)
        {
            var anvil = PhantomAnvilEvent.Entrance;
            if (item.ItemId != PhantomAnvilClient.TeleportItemId || rule.Destination.NpcId != anvil.Position.NpcId
                || townId != anvil.TownId || !await phantomAnvil.CanPlaceNpcAsync(ct).ConfigureAwait(false)
                || !await events.IsOpenAsync<PhantomAnvilEvent>(at, ct).ConfigureAwait(false))
                return new(ItemUsability.PlaceNotAllowed, []);
            // The native destination builder adds 30 to the minimap NPC Y (RVA 0x011328EB).
            destination = new(townId, anvil.AreaId, checked((short)anvil.Position.X),
                checked((short)(anvil.Position.Y + 30)), 0);
        }
        else
        {
            var gate = (await towns.GetAsync(townId, ct).ConfigureAwait(false))?.Gate;
            if (gate is null) return new(ItemUsability.PlaceNotAllowed, []);
            if (facts.Level < gate.MinimumLevel) return new(ItemUsability.LevelTooLow, []);
            destination = new(townId, checked((byte)gate.AreaId),
                checked((short)gate.Operand1), checked((short)gate.Operand2), 0);
        }
        var effects = new List<DomainEffect> { new ConsumeFromContainerEffect(source, item.ItemId, 1),
            new MoveToTownEffect(standing, destination, !channel.IsTransient, sourceArea, channel.ChannelId)
            {
                SharesDestinationPresence = npcArrival,
            } };
        if (judgement.CooldownFor(item.ItemId, rule.Use, useSessionCooldown: true) is { } cooldown)
            effects.Add(new StartItemCooldownEffect(item.ItemId, cooldown));
        return new(ItemUsability.Allowed, effects.AsReadOnly());
    }
}
