using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed class EquipmentSynthesizerRuleService(IEquipmentSynthesizerDefinitionSource definitions,
    IPackageOpeningRuleService rewards)
{
    private const int SacredSynthesizer = 1252;

    internal void ValidateInput(EquipmentSynthesizerInput input)
    {
        if (input.Mode > 2 || input.Synthesizer.Space is not (BusinessInventorySpace.Consumable or BusinessInventorySpace.QuickSlot)
            || input.First.Space != BusinessInventorySpace.CarriedEquipment
            || input.Second.Space != BusinessInventorySpace.CarriedEquipment || input.First == input.Second)
            throw new OpeningRejectedException(OpeningRejection.InvalidRequest, "Invalid synthesizer or material slots.");
    }

    internal OpeningSlotConsumption CatalystCost(BusinessSlot slot, ItemSnapshot? catalyst, DateTimeOffset now)
    {
        if (catalyst is not { ItemId: SacredSynthesizer } || catalyst.Lifetime.IsExpired(now))
            throw new OpeningRejectedException(OpeningRejection.MissingMaterial, "Sacred equipment synthesizer is unavailable.");
        return new(slot, SacredSynthesizer, 1);
    }

    internal async ValueTask<OpeningPreparedGrant> PrepareResultAsync(ItemSnapshot first, ItemSnapshot second,
        byte mode, DateTimeOffset now, int seed, CancellationToken ct)
    {
        ValidateMaterial(first, now);
        ValidateMaterial(second, now);
        var result = Draw(first.ItemId, second.ItemId, mode, seed);
        var prepared = await rewards.PrepareAsync([new(result, 1)], now, ct).ConfigureAwait(false);
        if (prepared.Length != 1 || prepared[0].Item is not { PremiumType: 0, Sealed: true,
            Placement: { WorldClass: ItemWorldClass.Equipment, Destination.Space: BusinessInventorySpace.CarriedEquipment } })
            throw new OpeningRejectedException(OpeningRejection.UnsupportedContent, "Synthesizer result is not sealed equipment.");
        return prepared[0];
    }

    private static void ValidateMaterial(ItemSnapshot item, DateTimeOffset now)
    {
        if (item is { SealFlag: 0 } or { EquipmentLockId: not 0 } or { SortLockFlag: not 0 }
            || EquipmentAmplification.IsUnpurified(item) || item.Lifetime.IsExpired(now))
            throw new OpeningRejectedException(OpeningRejection.WrongItem, "Synthesizer material is unsealed, locked, tainted or expired.");
    }

    private int Draw(int firstId, int secondId, byte mode, int seed)
    {
        var content = definitions.Load();
        if (!content.Items.TryGetValue(firstId, out var first) || !content.Items.TryGetValue(secondId, out var second)
            || first.Rarity != second.Rarity || first.Legacy != second.Legacy)
            throw new OpeningRejectedException(OpeningRejection.WrongItem, "Incompatible synthesizer equipment.");

        var group = mode == 0 ? first.Group : second.Group;
        if (mode < 2 && group.Length == 0)
            throw new OpeningRejectedException(OpeningRejection.InvalidChoice, "Missing synthesizer equipment group.");

        // The current archives lack 1252's separate level distribution. The accepted policy uses
        // the tooltip level interval and the templates' creation weights within it.
        var baseline = (first.Level + second.Level) / 2;
        var maximum = Math.Min(content.MaximumLevel, baseline + content.MaximumBonus);
        var pool = content.Items.Values.Where(x => x.Rarity == first.Rarity && x.Legacy == first.Legacy
            && x.Level >= baseline && x.Level <= maximum && (mode == 2 || x.Group == group)
            && x.ItemId != firstId && x.ItemId != secondId && (x.Legacy || x.CreationRate > 0)).ToArray();
        if (pool.Length == 0)
            throw new OpeningRejectedException(OpeningRejection.UnsupportedContent, "No eligible synthesizer result.");

        var random = new Random(seed);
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
