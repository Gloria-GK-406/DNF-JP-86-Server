using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events.Features.HotDeal;

internal sealed class HotDealDomainService(HotDealSchedule schedule, IHotDealPurchaseStore purchases,
    IDailyResetRuleService day, ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService runtime,
    ICharacterDomainService characters, ICharacterBusinessInventoryDomainService inventory,
    IMaterialConsumptionDomainService materials, IItemDeliveryDomainService delivery) : IHotDealDomainService
{
    private const int HeartItemId = 490003226;

    public bool Enabled => schedule.Offers.Count > 0;

    public bool CanShop(SelectedSessionIdentity session) => sessions.IsInWorld(session) && runtime.StandingOf(session) is not null;

    public async ValueTask<HotDealQuote?> QuoteAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        if (schedule.At(now) is not { } offer) return null;
        var state = await purchases.ReadAsync(account, day.PeriodDay(now), offer.Slot, ct).ConfigureAwait(false);
        return new(offer.Code, offer.Name, offer.Quantity, offer.Hearts, offer.Gold,
            offer.EndsAt.ToOffset(IDailyResetRuleService.BusinessOffset), Math.Max(0, offer.Stock - state.Sold), state.BoughtToday);
    }

    public async ValueTask<HotDealPurchase> PurchaseAsync(SelectedSessionIdentity session, string quoteCode,
        bool payGold, DateTimeOffset now, CancellationToken ct)
    {
        if (!CanShop(session)) return HotDealPurchase.Refused(HotDealStatus.NotInTown);
        if (schedule.At(now) is not { } offer) return HotDealPurchase.Refused(HotDealStatus.Closed);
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
            var costs = await HeartCostsAsync(session, offer.Hearts, ct).ConfigureAwait(false);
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
        CancellationToken ct)
    {
        var items = await inventory.FindCarriedItemsAsync(session.CharacterId, HeartItemId, ct).ConfigureAwait(false);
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
