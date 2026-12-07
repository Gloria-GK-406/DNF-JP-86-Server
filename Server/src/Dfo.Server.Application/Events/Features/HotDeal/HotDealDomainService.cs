using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events.Features.HotDeal;

internal sealed class HotDealDomainService(HotDealSchedule schedule, IHotDealPurchaseStore purchases,
    IDailyResetRuleService day, ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService runtime,
    ICharacterDomainService characters, ICharacterBusinessInventoryDomainService inventory,
    IMaterialConsumptionDomainService materials, IItemDeliveryDomainService delivery,
    IEventManagementDomainService events) : IHotDealDomainService
{
    private const int HeartItemId = 490003226;
    private const int EntranceNpcId = 20110;
    internal static TownNpcPlacement EntranceNpc { get; } = new(2, 2, new(1100, 190) { NpcId = EntranceNpcId }, FacesLeft: true);

    public bool Enabled => schedule.Offers.Count > 0;

    public bool CanShop(SelectedSessionIdentity session) => sessions.IsInWorld(session) && runtime.StandingOf(session) is not null;

    public bool CanUseNativePanel(SelectedSessionIdentity session) => schedule.NativePanelEnabled && Enabled && CanShop(session)
        && runtime.StandingOf(session)?.Position is { TownId: 2, AreaId: 2 };

    public async ValueTask<bool> CanAccessNpcShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now, CancellationToken ct)
    {
        if (npcId != EntranceNpcId) return true;
        return runtime.StandingOf(session)?.Position is { TownId: 2, AreaId: 2 }
            && await IsOpenAsync(now, ct).ConfigureAwait(false);
    }

    internal static async ValueTask<bool> CanPlaceNpcAsync(ITownDefinitionSource towns, CancellationToken ct)
    {
        var area = (await towns.GetAsync(EntranceNpc.TownId, ct).ConfigureAwait(false))?.AreaAt(EntranceNpc.AreaId);
        if (area is null) return false;
        var map = area.MapPath.Replace('\\', '/');
        var nameStart = map.LastIndexOf('/') + 1;
        foreach (var candidate in new[] { map, map.Insert(nameStart, "(r)"), map.Insert(nameStart, "(f)") })
            if ((await towns.GetNpcIdsAsync(candidate, ct).ConfigureAwait(false)).Contains(EntranceNpcId))
                return false;
        return await towns.GetMapGeometryAsync(map, ct).ConfigureAwait(false) is { NpcPositions: not null };
    }

    private ValueTask<bool> IsOpenAsync(DateTimeOffset now, CancellationToken ct) => Enabled
        ? events.IsOpenAsync<HotDealEvent>(now, ct) : ValueTask.FromResult(false);

    public async ValueTask<HotDealQuote?> QuoteAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        if (schedule.At(now) is not { } offer || !await IsOpenAsync(now, ct).ConfigureAwait(false)) return null;
        var state = await purchases.ReadAsync(account, day.PeriodDay(now), offer.Slot, ct).ConfigureAwait(false);
        return new(offer.Code, offer.Name, offer.ItemId, offer.Quantity, offer.Hearts, offer.Gold,
            offer.EndsAt.ToOffset(IDailyResetRuleService.BusinessOffset), Math.Max(0, offer.Stock - state.Sold), state.BoughtToday);
    }

    public async ValueTask<HotDealPurchase> PurchaseAsync(SelectedSessionIdentity session, string quoteCode,
        bool payGold, DateTimeOffset now, CancellationToken ct, BusinessSlot? requiredHeartSlot = null)
    {
        if (requiredHeartSlot.HasValue ? !CanUseNativePanel(session) : !CanShop(session))
            return HotDealPurchase.Refused(HotDealStatus.NotInTown);
        if (schedule.At(now) is not { } offer || !await IsOpenAsync(now, ct).ConfigureAwait(false))
            return HotDealPurchase.Refused(HotDealStatus.Closed);
        if (!string.Equals(offer.Code, quoteCode, StringComparison.OrdinalIgnoreCase))
            return HotDealPurchase.Refused(HotDealStatus.QuoteChanged);

        var gameDay = day.PeriodDay(now);
        // The conditional insert gives all database writers one stock and quota decision.
        if (!await purchases.TryRecordAsync(session.AccountId, gameDay, offer.Slot, offer.Stock, ct).ConfigureAwait(false))
        {
            var state = await purchases.ReadAsync(session.AccountId, gameDay, offer.Slot, ct).ConfigureAwait(false);
            return HotDealPurchase.Refused(state.BoughtToday ? HotDealStatus.AlreadyBought : HotDealStatus.SoldOut);
        }

        int? gold = null;
        IReadOnlyList<MaterialDebit> debits = [];
        if (payGold)
        {
            gold = await characters.Get(session.CharacterId).TrySpendGoldAsync(offer.Gold, ct).ConfigureAwait(false);
            if (gold is null) throw new HotDealPaymentException();
        }
        else
        {
            var costs = await HeartCostsAsync(session, offer.Hearts, requiredHeartSlot, ct).ConfigureAwait(false);
            if (costs is null) throw new HotDealPaymentException();
            var payment = await materials.ConsumeAsync(session, costs, ct).ConfigureAwait(false);
            if (!payment.Success) throw new HotDealPaymentException();
            debits = payment.Debits;
        }

        await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, [new(offer.ItemId, offer.Quantity)],
            "限时特卖", ct).ConfigureAwait(false);
        return new(HotDealStatus.Success, debits, gold);
    }

    private async ValueTask<IReadOnlyList<MaterialCost>?> HeartCostsAsync(SelectedSessionIdentity session, int amount,
        BusinessSlot? requiredHeartSlot, CancellationToken ct)
    {
        var items = await inventory.FindCarriedItemsAsync(session.CharacterId, HeartItemId, ct).ConfigureAwait(false);
        if (requiredHeartSlot is { } required && !(items ?? []).Any(item => item.BusinessSlot == required
            && item.IsPile && item.Count > 0 && item.Snapshot.EquipmentLockId == 0))
            return null;
        var costs = new List<MaterialCost>();
        foreach (var item in items ?? [])
        {
            if (item.BusinessSlot is not { } slot || !slot.Space.IsCarriedItemSpace()
                || !item.IsPile || item.Snapshot.EquipmentLockId != 0)
                continue;
            var count = Math.Min(amount, item.Count);
            costs.Add(new(slot, HeartItemId, count));
            amount -= count;
            if (amount == 0) return costs;
        }
        return null;
    }
}
