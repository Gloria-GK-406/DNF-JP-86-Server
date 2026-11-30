using System.Runtime.CompilerServices;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Marriage;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Marriage;

internal sealed class MarriageTravelDomainService(
    IMarriageRelations relations,
    ISelectedSessionDomainService sessions,
    IOnlineCharacterRuntimeDomainService runtime,
    IChannelEntryDomainService channels,
    MarriageTravelRuleService rules,
    ICharacterQuestLogDomainService quests,
    IBusinessInventorySlotDomainService slots,
    IItemUseRuleService itemRules,
    ICharacterItemUseDomainService itemUse,
    IOpeningInventoryDomainService inventory,
    TimeProvider clock) : IMarriageTravelDomainService
{
    private sealed record Offer(Guid Relation, TownAreaKey Origin, TownAreaMember Partner, BusinessSlot Slot,
        int ItemId, DateTimeOffset ExpiresAt);

    private sealed record Ticket(int ItemId, ItemCooldownPolicy? Cooldown);

    // One outstanding confirmation per exact selection, released with that selection.
    private readonly ConditionalWeakTable<SelectedSessionIdentity, Offer> offers = new();
    private static readonly TimeSpan ConfirmationLifetime = TimeSpan.FromMinutes(1);

    public async ValueTask<SpouseLocation?> LocateAsync(SelectedSessionIdentity actor, uint partnerId, BusinessSlot? ticket, CancellationToken ct)
    {
        GameplayWriteAssertion.Writing(nameof(MarriageTravelDomainService) + "." + nameof(LocateAsync));
        offers.Remove(actor);
        if (ticket is not { } slot) return null;

        var pair = await FindPairAsync(actor, partnerId, ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        if (pair is not { } found
            || await ReadTicketAsync(actor, slot, now, ct).ConfigureAwait(false) is not { } usable)
            return null;

        offers.Add(actor, new(found.Relation, found.Origin.Area, found.Partner, slot,
            usable.ItemId, now + ConfirmationLifetime));
        return new(found.Partner.Area.ChannelId, found.Partner.Position);
    }

    public async ValueTask<SpouseTravelResult> TravelAsync(SelectedSessionIdentity actor, BusinessSlot? ticket,
        int town, int area, int x, int y, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        GameplayWriteAssertion.Writing(nameof(MarriageTravelDomainService) + "." + nameof(TravelAsync));
        footprint.DemandEffects(new(actor.AccountId, actor.CharacterId, actor));

        var now = clock.GetUtcNow();
        if (!offers.TryGetValue(actor, out var offer) || offer.ExpiresAt <= now || offer.Slot != ticket
            || (town, area, x, y) != (offer.Partner.Area.TownId, offer.Partner.Area.AreaId, offer.Partner.Position.X, offer.Partner.Position.Y))
            return new();

        offers.Remove(actor);
        var pair = await FindPairAsync(actor, checked((uint)offer.Partner.CharacterId.Value), ct).ConfigureAwait(false);
        if (pair is not { } found || found.Relation != offer.Relation || found.Origin.Area != offer.Origin
            || found.Partner.Session != offer.Partner.Session || found.Partner.Area != offer.Partner.Area
            || await ReadTicketAsync(actor, offer.Slot, now, ct).ConfigureAwait(false) is not { } usable
            || usable.ItemId != offer.ItemId
            || !sessions.IsInWorld(found.Partner.Session))
            return new();

        var effects = new List<DomainEffect>
        {
            new ConsumeFromContainerEffect(offer.Slot, usable.ItemId, 1),
            new MoveToTownEffect(found.Origin.Position, found.Partner.Position, true,
                found.Origin.Area, found.Partner.Area.ChannelId) { SharesDestinationPresence = true },
        };
        if (usable.Cooldown is { } cooldown)
            effects.Add(new StartItemCooldownEffect(usable.ItemId, cooldown));

        var applied = await inventory.ApplyAsync(actor, effects, now, footprint, ct).ConfigureAwait(false);
        return new(new(found.Origin, applied.Applied.Changes<TownPositionChange>().Single(),
            applied.Inventory, usable.ItemId, usable.Cooldown?.Duration ?? TimeSpan.Zero));
    }

    private async ValueTask<(Guid Relation, TownAreaMember Origin, TownAreaMember Partner)?> FindPairAsync(
        SelectedSessionIdentity actor, uint partnerId, CancellationToken ct)
    {
        if (!sessions.IsInWorld(actor) || runtime.StandingOf(actor) is not { } origin
            || await relations.ForSessionAsync(actor, ct).ConfigureAwait(false) is not { Stage: MarriageStage.Married } relation)
            return null;

        var partner = relation.Proposer.CharacterId == actor.CharacterId ? relation.Recipient : relation.Proposer;
        if (partner.CharacterId.Value != partnerId
            || !sessions.TryGetInWorld(partner.CharacterId, out var live) || live.AccountId != partner.AccountId
            || live.ListenerPort != actor.ListenerPort || runtime.StandingOf(live) is not { SharesTownPresence: true } target
            || origin.Area.ChannelId != target.Area.ChannelId
            || !await rules.AllowsAreaPairAsync(origin.Area, target.Area, ct).ConfigureAwait(false))
            return null;

        var channel = await channels.ResolveAsync(actor.ListenerPort, ct).ConfigureAwait(false);
        if (await rules.RequirementsForAsync(channel, target, ct).ConfigureAwait(false) is not { } destination)
            return null;

        var progress = await itemUse.FactsAsync(actor.CharacterId, null, clock.GetUtcNow(), ct).ConfigureAwait(false);
        if (progress is null || progress.Level < destination.MinimumLevel) return null;
        if (destination.RequiredQuestIds.Count != 0)
        {
            var cleared = await quests.LogOf(actor.AccountId, actor.CharacterId).ClearedAsync(ct).ConfigureAwait(false);
            if (!destination.RequiredQuestIds.All(id => cleared.Any(quest => quest.QuestId == id && quest.Mark != 0)))
                return null;
        }
        return (relation.Id, origin, target);
    }

    private async ValueTask<Ticket?> ReadTicketAsync(SelectedSessionIdentity actor, BusinessSlot source,
        DateTimeOffset now, CancellationToken ct)
    {
        if (source.Space is not (BusinessInventorySpace.QuickSlot or BusinessInventorySpace.Consumable)
            || slots.Find(actor.CharacterId, source) is not { } bound
            || await bound.Container.GetAsync(bound.Slot.Index, ct).ConfigureAwait(false)
                is not { IsPile: true, Count: > 0 } item
            || item.Snapshot.EquipmentLockId != 0 || item.Snapshot.Lifetime.IsExpired(now))
            return null;

        if (await rules.TicketRuleAsync(item.ItemId, ct).ConfigureAwait(false) is not { } use)
            return null;

        var cooldown = itemRules.CooldownFor(item.ItemId, use, useSessionCooldown: true);
        if (await itemUse.FactsAsync(actor.CharacterId, cooldown, now, ct).ConfigureAwait(false) is not { } facts
            || itemRules.Judge(use, facts) != ItemUsability.Allowed)
            return null;

        return new(item.ItemId, cooldown);
    }
}
