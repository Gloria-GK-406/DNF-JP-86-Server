using Dfo.Server.Abstractions.Chat;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Chat;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Chat;

internal sealed class ChatItemLinkDomainService(ICharacterBusinessInventoryDomainService inventory,
    IItemCatalogRuleService catalog) : IChatItemLinkDomainService
{
    public async ValueTask<IReadOnlyList<ChatItemDisplay>> ReadAsync(CharacterId speaker,
        IReadOnlyList<ChatItemLinkKey> links, CancellationToken ct)
    {
        var container = inventory.GetStore(speaker, BusinessInventoryStoreKind.Item)
            .FindContainer(BusinessInventorySpace.CarriedEquipment);
        if (container is null) return [];

        var items = await container.GetAllAsync(ct).ConfigureAwait(false);
        var displays = new List<ChatItemDisplay>(links.Count);
        foreach (var key in links)
        {
            var matches = items.Where(item => item.ItemId == key.ItemId && item.Snapshot.InstanceValue == key.AttributeSeed)
                .Take(2).ToArray();
            if (matches is not [var item] || !CanDisplay(item.Snapshot)) return [];

            var name = await catalog.ItemNameAsync(key.ItemId, ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(name)) return [];

            var snapshot = item.Snapshot;
            displays.Add(new(key, name, snapshot.Attribute, snapshot.Durability, snapshot.SealFlag == 1,
                snapshot.EnchantCardId, snapshot.EnchantUpgradeCount, snapshot.AmplifyType, snapshot.AmplifyValue));
        }
        return displays;
    }

    // Extended attributes need a verified preview layout before these items can be linked.
    private static bool CanDisplay(ItemSnapshot item) =>
        item.ItemUid is not null && item.Type == ItemTraits.Equipment && !item.IsPile && !item.IsMirror
        && item.Lifetime.IsPermanent && item.SealFlag <= 1
        && item.AppearanceItemId is null && item.ChronicleOption0.Id == 0 && item.ChronicleOption1.Id == 0
        && item.EmblemId1 == 0 && item.EmblemId2 == 0 && item.Rune == 0 && item.GuardianGems == default
        && item.RandomOption0.Type == 0 && item.RandomOption1.Type == 0 && item.RandomOption2.Type == 0
        && item.RandomOptionState == 0 && item.RandomOptionChangeState == 0
        && item.GenuineUpgrade == 0 && item.EmancipateEquipmentLevel == 0 && item.TradeRestriction == 0
        && item.GrowthExperience == 0 && item.GrowthMaintainedFatigue == 0;
}
