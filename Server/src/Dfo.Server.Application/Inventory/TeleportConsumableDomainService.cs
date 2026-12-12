using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class TeleportConsumableDomainService(ISelectedSessionDomainService sessions,
    ICharacterActivityAdmission activityAdmission, IOnlineCharacterRuntimeDomainService onlineCharacters,
    IBusinessInventorySlotDomainService slots, ICharacterItemUseDomainService itemUse,
    ITeleportConsumableRuleService rules, IItemUseRuleService judgement,
    NpcTeleportDestinations npcDestinations, IApplyEffectsDomainService effects, TimeProvider clock) : ITeleportConsumableDomainService
{
    public async ValueTask<TeleportConsumableResult> UseAsync(SelectedSessionIdentity session, BusinessSlot source,
        int expectedItemId, TeleportTarget target, ChannelEntryIdentity channel, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (!sessions.IsInWorld(session) || activityAdmission.Conflict(ActivityAdmission.TeleportConsumable, session) is not null
            || onlineCharacters.StandingOf(session) is not { } member
            || onlineCharacters.PositionOf(session) is not { } standing)
            return new(ItemUsability.CharacterStateUnavailable);
        var bound = slots.Find(session.CharacterId, source);
        var item = bound is null ? null : await bound.Container.GetAsync(bound.Slot.Index, ct).ConfigureAwait(false);
        if (item is null || item.ItemId != expectedItemId) return new(ItemUsability.NotAUsableItem);
        var rule = await rules.RuleForAsync(item.ItemId, ct).ConfigureAwait(false);
        if (rule is null) return new(ItemUsability.NotAUsableItem);
        var at = clock.GetUtcNow();
        var facts = await itemUse.FactsAsync(session.CharacterId,
            judgement.CooldownFor(item.ItemId, rule.Use, useSessionCooldown: true), at, ct).ConfigureAwait(false);
        if (facts is null) return new(ItemUsability.CharacterStateUnavailable);
        var townId = target.TownId;
        // A gate potion asks for a town; an NPC potion asks for the NPC's own town and area.
        if (rule.Destination.NpcId is null != target.NpcAreaId is null) return new(ItemUsability.PlaceNotAllowed);
        var npcDestination = rule.Destination.NpcId is { } npcId
            ? await npcDestinations.DestinationAsync(npcId, item.ItemId, townId, at, ct).ConfigureAwait(false) : null;
        if (target.NpcAreaId is { } npcArea && npcDestination?.AreaId != npcArea) return new(ItemUsability.PlaceNotAllowed);
        var plan = await rules.BuildAsync(rule, source, item, facts, standing, townId, channel, member.Area,
            npcDestination, at, ct).ConfigureAwait(false);
        if (plan.Status != ItemUsability.Allowed) return new(plan.Status);
        var applied = await effects.ApplyAsync(new(session.AccountId, session.CharacterId, at, footprint, session), plan.Effects, ct).ConfigureAwait(false);
        var remaining = applied.Changes<ContainerConsumptionChange>().Single().RemainingCount;
        return new(ItemUsability.Allowed, new(session, source, item.ItemId, remaining,
            applied.Changes<TownPositionChange>().Single(),
            applied.Changes<ItemCooldownChange>().SingleOrDefault()?.Duration ?? TimeSpan.Zero, at,
            remaining == 0 ? null : item.Snapshot with { Count = remaining }, item.ItemUid)
        {
            ArrivedAtNpc = rule.Destination.NpcId is not null,
        });
    }
}
