using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
namespace Dfo.Server.Application.Inventory;
internal sealed class SharedEffectDomainService(ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService onlineCharacters,
    IBusinessInventorySlotDomainService inventory, IItemUseEffectDomainService effects, TimeProvider clock) : ISharedEffectDomainService
{
    public async ValueTask<SharedEffectUseResult> UseAsync(SelectedSessionIdentity actor, BusinessSlot slot, int itemId, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandActive(actor);
        if (!sessions.IsInWorld(actor) || onlineCharacters.StandingOf(actor) is not { } member
            || !slot.Space.IsCarriedItemSpace() || itemId <= 0) return new(false);
        var bound = inventory.Find(actor.CharacterId, slot);
        var item = bound is null ? null : await bound.Container.GetAsync(bound.Slot.Index, ct).ConfigureAwait(false);
        if (item is null || item.ItemId != itemId) return new(false);
        footprint.DemandActive(actor);
        var used = await effects.UseSharedEffectAsync(actor, slot, item, footprint, ct).ConfigureAwait(false);
        if (used is not ({ Status: ItemUsability.Allowed }, var selector)) return new(false);
        var remaining = await bound!.Container.GetAsync(bound.Slot.Index, ct).ConfigureAwait(false);
        return new(true, selector, new(remaining?.Snapshot, clock.GetUtcNow()));
    }
}
