using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Creatures;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Creatures;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class CargoTransportStoneDomainService(ISelectedSessionDomainService sessions,
    ITownAreaDomainService areas, ITownDefinitionSource towns, IDungeonParticipationDomainService dungeons,
    IBusinessInventorySlotDomainService slots, ICargoTransportStoneDefinitionSource definitions,
    IEquipmentDefinitionSource equipmentDefinitions, ICreatureRuleService creatureRules,
    ICharacterRosterDomainService roster, IItemUseRuleService usage, ICharacterItemUseDomainService itemUse,
    ConsumableCooldownDomainService cooldowns, IItemLifecycleDomainService lifecycle,
    IMailboxDomainService mailbox, ICreatureDomainService creatures, TimeProvider clock)
    : ICargoTransportStoneDomainService
{
    public async ValueTask<CargoTransportReceipt> TransferAsync(SelectedSessionIdentity session,
        BusinessSlot stoneSlot, BusinessSlot targetSlot, uint targetRosterPosition,
        IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandActive(session);
        var isPet = targetSlot.Space == BusinessInventorySpace.CreatureInventory;
        if (stoneSlot.Space is not (BusinessInventorySpace.Consumable or BusinessInventorySpace.QuickSlot)
            || !isPet && (targetSlot.Space != BusinessInventorySpace.CarriedEquipment || targetRosterPosition != 0))
            throw Reject(CargoTransportRefusal.InvalidRequest);

        var area = areas.Find(session.CharacterId);
        if (!sessions.IsInWorld(session) || area?.Session != session || dungeons.Find(session.CharacterId) is not null
            || (await towns.GetAsync(area.Area.TownId, ct).ConfigureAwait(false))?.AreaAt(area.Area.AreaId)?.Kind
                != TownAreaKind.Gate)
            throw Reject(CargoTransportRefusal.Unavailable);

        var at = clock.GetUtcNow();
        var source = FindOwnedSource(session.CharacterId, stoneSlot);
        var stone = source is null ? null : await source.Container.GetAsync(stoneSlot.Index, ct).ConfigureAwait(false);
        if (stone is not { IsPile: true, Count: > 0 and <= ushort.MaxValue }
            || InvalidInstance(stone.Snapshot, at) || Locked(stone.Snapshot)
            || definitions.Stone(stone.ItemId) is not { } stoneDefinition || stoneDefinition.Creature != isPet)
            throw Reject(CargoTransportRefusal.StoneUnavailable);
        if (stoneDefinition.HasMaterialRequirement)
            throw Reject(CargoTransportRefusal.UnsupportedMaterials);
        var use = await usage.RuleForAsync(stone.ItemId, ct).ConfigureAwait(false);
        if (use is not { IsReadable: true, IsConsumedOnUse: true })
            throw Reject(CargoTransportRefusal.StoneUnavailable);
        var cooldown = usage.CooldownFor(stone.ItemId, use);
        var facts = await itemUse.FactsAsync(session.CharacterId, cooldown, at, ct).ConfigureAwait(false);
        if (facts is null || usage.Judge(use, facts with { Place = ItemUsePlace.SeriaRoom }) != ItemUsability.Allowed)
            throw Reject(CargoTransportRefusal.StoneUnavailable);

        var from = FindOwnedSource(session.CharacterId, targetSlot);
        var target = from is null ? null : await from.Container.GetAsync(targetSlot.Index, ct).ConfigureAwait(false);
        if (target is not { IsPile: false, ItemUid.Value: > 0 } || InvalidInstance(target.Snapshot, at))
            throw Reject(CargoTransportRefusal.TargetMissing);
        if (Locked(target.Snapshot)) throw Reject(CargoTransportRefusal.TargetLocked);

        var count = isPet ? 1 : await EquipmentStoneCountAsync(stoneDefinition, target, ct).ConfigureAwait(false);
        if (count > stone.Count) throw Reject(CargoTransportRefusal.StoneUnavailable);
        var destinationIndex = isPet
            ? await SendPetAsync(session, from!.Container, target, targetRosterPosition, ct).ConfigureAwait(false)
            : await StoreEquipmentAsync(session, from!.Container, target, ct).ConfigureAwait(false);
        var remaining = await ItemContainerOperations.ConsumeAsync(source!.Container, stone, count, lifecycle, ct).ConfigureAwait(false);
        if (cooldown is { } policy)
            await cooldowns.StartAsync(session, stone.ItemId, policy, at, ct).ConfigureAwait(false);

        var touched = new List<BusinessSlot> { stoneSlot, targetSlot };
        if (!isPet) touched.Add(new(BusinessInventorySpace.AccountCargo, destinationIndex));
        footprint.RecordInventorySlots(session, touched);
        var pets = isPet
            ? (await creatures.GetStore(session.CharacterId).ReadAllAsync(ct).ConfigureAwait(false))
                .Select(CreatureRuntimeProjection.Build).ToArray()
            : null;
        return new(stoneSlot, remaining == 0 ? null : stone.Snapshot with { Count = remaining }, targetSlot,
            destinationIndex, isPet ? null : target.Snapshot, pets, at);
    }

    private async ValueTask<int> EquipmentStoneCountAsync(CargoTransportStoneDefinition stone, ItemReference target,
        CancellationToken ct)
    {
        if (target.Type != ItemTraits.Equipment || target.Snapshot.LegacyKind != 1
            || definitions.EquipmentRule(stone.Type) is not { } rule
            || await equipmentDefinitions.GetEquipmentAsync(target.ItemId, ct).ConfigureAwait(false) is not { } equipment
            || !CanStoreEquipment(stone, rule, equipment, target.Snapshot))
            throw Reject(CargoTransportRefusal.TargetMissing);
        var level = Math.Max(1, equipment.MinimumLevel);
        var levelWeight = rule.LevelWeights.Where(band => level >= band.Key && level - band.Key < 10)
            .Select(band => band.Value).FirstOrDefault();
        var rarityWeight = rule.RarityWeights.GetValueOrDefault(equipment.Rarity);
        if (levelWeight <= 0 || rarityWeight <= 0) throw Reject(CargoTransportRefusal.TargetMissing);
        return checked(levelWeight * rarityWeight);
    }

    private async ValueTask<int> StoreEquipmentAsync(SelectedSessionIdentity session, IBusinessItemContainer from,
        ItemReference target, CancellationToken ct)
    {
        var cargo = slots.Find(session.CharacterId, new(BusinessInventorySpace.AccountCargo, 0))?.Container;
        if (cargo is null || !cargo.StorageId.TryGetAccountCargoOwner(out var owner) || owner != session.AccountId)
            throw Reject(CargoTransportRefusal.CargoDisabled);
        var capacity = await cargo.OpenSlotCountAsync(ct).ConfigureAwait(false);
        if (capacity <= 0) throw Reject(CargoTransportRefusal.CargoDisabled);
        var occupied = (await cargo.GetAllAsync(ct).ConfigureAwait(false)).Select(item => item.SlotIndex).ToHashSet();
        var index = Enumerable.Range(0, capacity).FirstOrDefault(slot => !occupied.Contains(slot), -1);
        if (index < 0) throw Reject(CargoTransportRefusal.CargoFull);
        var record = await from.TakeAsync(target, null, ct).ConfigureAwait(false);
        await cargo.PutAsync(index, record, ct).ConfigureAwait(false);
        return index;
    }

    private static bool CanStoreEquipment(CargoTransportStoneDefinition stone, CargoTransportEquipmentRule rule,
        EquipmentDefinition equipment, ItemSnapshot item)
    {
        return equipment.AttachType is "trade" or "sealing" or "sealing trade"
            && !equipment.ImpossibleContents.Contains("account cargo")
            && equipment.Rarity >= 0 && equipment.Rarity < stone.Rarities.Count && stone.Rarities[equipment.Rarity] == 1
            && rule.EquipmentTypes.Contains(equipment.EquipmentType)
            && (rule.IncludedItems.Count == 0 || rule.IncludedItems.Contains(item.ItemId))
            && !rule.ExcludedItems.Contains(item.ItemId)
            && !(rule.ExcludesGrowthEquipment && equipment.IsGrowthEquipment);
    }

    private async ValueTask<int> SendPetAsync(SelectedSessionIdentity session, IBusinessItemContainer from,
        ItemReference target, uint position, CancellationToken ct)
    {
        if (target.Type != ItemTraits.Creature || target.Snapshot.LegacyKind != 5
            || target.Snapshot.CreatureDetail is null
            || await creatureRules.GetAsync(target.ItemId, ct).ConfigureAwait(false) is not { IsEgg: false })
            throw Reject(CargoTransportRefusal.TargetMissing);
        var accountRoster = await roster.GetAccountRosterAsync(session.AccountId, ct).ConfigureAwait(false);
        if (position >= accountRoster.Characters.Count)
            throw Reject(CargoTransportRefusal.TargetMissing);
        var recipient = accountRoster.Characters[(int)position].CharacterId;
        if (recipient == session.CharacterId)
            throw Reject(CargoTransportRefusal.TargetMissing);

        var record = await from.TakeAsync(target, null, ct).ConfigureAwait(false);
        var mail = MailBuilder.FromSystem(recipient).WithText("宠物跨界石", "跨界宠物已送达，请领取附件。")
            .AddEquipment(new ItemIdentity(target.ItemUid!.Value.Value)).Build();
        await mailbox.SendPreparedAsync(mail, [new(mail.Attachments.Single(), [record])], ct).ConfigureAwait(false);
        return (int)position;
    }

    private static bool InvalidInstance(ItemSnapshot item, DateTimeOffset at) =>
        item.IsMirror || item.TradeRestriction != 0 || item.Lifetime.IsExpired(at);

    private BoundInventorySlot? FindOwnedSource(CharacterId owner, BusinessSlot slot)
    {
        var bound = slots.Find(owner, slot);
        return bound is not null && bound.Container.StorageId.TryGetCharacterOwner(out var actual, out _)
            && actual == owner ? bound : null;
    }

    private static bool Locked(ItemSnapshot item) => item.EquipmentLockId != 0 || item.SortLockFlag != 0;

    private static CargoTransportRejectedException Reject(CargoTransportRefusal reason) => new(reason);
}
