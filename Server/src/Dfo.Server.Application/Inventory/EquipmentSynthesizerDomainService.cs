using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class EquipmentSynthesizerDomainService(
    ISelectedSessionDomainService sessions, ITownAreaDomainService towns, IEquipmentDomainService equipment,
    IBusinessInventorySlotDomainService slots, EquipmentSynthesizerRuleService rules,
    IApplyEffectsDomainService effects, TimeProvider clock)
    : IEquipmentSynthesizerDomainService
{
    public async ValueTask<EquipmentSynthesizerReceipt> CompoundAsync(SelectedSessionIdentity session,
        EquipmentSynthesizerInput input, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (!sessions.IsInWorld(session) || towns.Find(session.CharacterId)?.Session != session)
            throw new OpeningRejectedException(OpeningRejection.NoSession, "Equipment synthesis requires an active town session.");
        rules.ValidateInput(input);

        var now = clock.GetUtcNow();
        var source = slots.Find(session.CharacterId, input.Synthesizer);
        var synthesizer = source is null ? null : await source.Container.GetAsync(input.Synthesizer.Index, ct).ConfigureAwait(false);
        var cost = rules.CatalystCost(input.Synthesizer, synthesizer?.Snapshot, now);

        var first = await ReadMaterialAsync(input.First).ConfigureAwait(false);
        var second = await ReadMaterialAsync(input.Second).ConfigureAwait(false);
        var grant = await rules.PrepareResultAsync(first.Snapshot, second.Snapshot, input.Mode, now, Random.Shared.Next(), ct)
            .ConfigureAwait(false);

        var applied = await effects.ApplyAsync(new(session.AccountId, session.CharacterId, now, footprint, session),
            [new DestroyEquipmentEffect(new(first, first.ItemId)), new DestroyEquipmentEffect(new(second, second.ItemId)),
                new ConsumeFromContainerEffect(cost.Slot, cost.ItemId, cost.Count),
                new GrantPreparedItemEffect(grant, ItemDeliveryMode.InventoryOnly)], ct).ConfigureAwait(false);
        var result = applied.Changes<PreparedItemGrantChange>().Single().Slots.Single();
        var changes = await EquipmentEffectReceiptProjection.FinalSlotsAsync(session.CharacterId, applied, slots, ct).ConfigureAwait(false);
        var resultItem = changes.Single(x => x.Slot == result).Core
            ?? throw new InvalidOperationException("Synthesized equipment is missing from the result slot.");
        return new(result, resultItem, changes, now);

        async ValueTask<ItemReference> ReadMaterialAsync(BusinessSlot slot)
        {
            var instance = await equipment.Of(session.CharacterId).FindAtAsync(slot, ct).ConfigureAwait(false);
            if (instance is null)
                throw new OpeningRejectedException(OpeningRejection.WrongItem, "Synthesizer material is missing.");
            return await instance.ReadAsync(ct).ConfigureAwait(false);
        }
    }
}
