using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class EquipmentSynthesizerRuleService(IEquipmentSynthesizerDefinitionSource definitions)
{
    internal int Draw(int firstId, int secondId, byte mode, Random random)
    {
        var content = definitions.Load();
        if (!content.Items.TryGetValue(firstId, out var first) || !content.Items.TryGetValue(secondId, out var second)
            || first.Rarity != second.Rarity || first.Legacy != second.Legacy)
            throw new OpeningRejectedException(OpeningRejection.WrongItem, "Incompatible synthesizer equipment.");

        var group = mode == 0 ? first.Group : second.Group;
        if (mode < 2 && group.Length == 0)
            throw new OpeningRejectedException(OpeningRejection.InvalidChoice, "Missing synthesizer equipment group.");

        // Candidate policy: the current archives lack 1252's separate level distribution.
        // Keep the tooltip level interval and use the templates' creation weights within it.
        var baseline = (first.Level + second.Level) / 2;
        var maximum = Math.Min(content.MaximumLevel, baseline + content.MaximumBonus);
        var pool = content.Items.Values.Where(x => x.Rarity == first.Rarity && x.Legacy == first.Legacy
            && x.Level >= baseline && x.Level <= maximum && (mode == 2 || x.Group == group)
            && x.ItemId != firstId && x.ItemId != secondId && (x.Legacy || x.CreationRate > 0)).ToArray();
        if (pool.Length == 0)
            throw new OpeningRejectedException(OpeningRejection.UnsupportedContent, "No eligible synthesizer result.");

        long remaining = random.NextInt64(pool.Sum(Weight));
        foreach (var item in pool)
        {
            remaining -= Weight(item);
            if (remaining < 0) return item.ItemId;
        }
        throw new InvalidOperationException("Synthesizer draw did not select a result.");
    }

    private static long Weight(EquipmentSynthesizerTemplate item) => Math.Max(1, item.CreationRate);
}

internal sealed class EquipmentSynthesizerDomainService(
    ISelectedSessionDomainService sessions, ITownAreaDomainService towns, IEquipmentDomainService equipment,
    IBusinessInventorySlotDomainService slots, EquipmentSynthesizerRuleService rules,
    IPackageOpeningRuleService rewards, IApplyEffectsDomainService effects, TimeProvider clock)
    : IEquipmentSynthesizerDomainService
{
    private const int SacredSynthesizer = 1252;

    public async ValueTask<EquipmentSynthesizerReceipt> CompoundAsync(SelectedSessionIdentity session,
        EquipmentSynthesizerInput input, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (!sessions.IsInWorld(session) || towns.Find(session.CharacterId)?.Session != session)
            throw new OpeningRejectedException(OpeningRejection.NoSession, "Equipment synthesis requires an active town session.");
        if (input.Mode > 2 || input.Synthesizer.Space is not (BusinessInventorySpace.Consumable or BusinessInventorySpace.QuickSlot)
            || input.First.Space != BusinessInventorySpace.CarriedEquipment
            || input.Second.Space != BusinessInventorySpace.CarriedEquipment || input.First == input.Second)
            throw new OpeningRejectedException(OpeningRejection.InvalidRequest, "Invalid synthesizer or material slots.");

        var now = clock.GetUtcNow();
        var source = slots.Find(session.CharacterId, input.Synthesizer);
        var synthesizer = source is null ? null : await source.Container.GetAsync(input.Synthesizer.Index, ct).ConfigureAwait(false);
        if (synthesizer is not { ItemId: SacredSynthesizer } || synthesizer.Snapshot.Lifetime.IsExpired(now))
            throw new OpeningRejectedException(OpeningRejection.MissingMaterial, "Sacred equipment synthesizer is unavailable.");

        var first = await ReadMaterialAsync(input.First).ConfigureAwait(false);
        var second = await ReadMaterialAsync(input.Second).ConfigureAwait(false);
        var resultId = rules.Draw(first.ItemId, second.ItemId, input.Mode, Random.Shared);
        var prepared = await rewards.PrepareAsync([new(resultId, 1)], now, ct).ConfigureAwait(false);
        if (prepared.Length != 1 || prepared[0].Item is not { PremiumType: 0, Sealed: true,
            Placement: { WorldClass: ItemWorldClass.Equipment, Destination.Space: BusinessInventorySpace.CarriedEquipment } })
            throw new OpeningRejectedException(OpeningRejection.UnsupportedContent, "Synthesizer result is not sealed equipment.");

        var applied = await effects.ApplyAsync(new(session.AccountId, session.CharacterId, now, footprint, session),
            [new DestroyEquipmentEffect(new(first, first.ItemId)), new DestroyEquipmentEffect(new(second, second.ItemId)),
                new ConsumeFromContainerEffect(input.Synthesizer, SacredSynthesizer, 1),
                new GrantPreparedItemEffect(prepared[0], ItemDeliveryMode.InventoryOnly)], ct).ConfigureAwait(false);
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
            var item = await instance.ReadAsync(ct).ConfigureAwait(false);
            if (item.Snapshot is { SealFlag: 0 } or { EquipmentLockId: not 0 } or { SortLockFlag: not 0 }
                || EquipmentAmplification.IsUnpurified(item.Snapshot) || item.Snapshot.Lifetime.IsExpired(now))
                throw new OpeningRejectedException(OpeningRejection.WrongItem, "Synthesizer material is unsealed, locked, tainted or expired.");
            return item;
        }
    }
}
