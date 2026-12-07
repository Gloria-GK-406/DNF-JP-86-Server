using System.Runtime.CompilerServices;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events.Features.HotDeal;

internal sealed class HotDealDomainService(HotDealRuleService rules, IHotDealPurchaseStore purchases,
    IDailyResetRuleService day, ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService runtime,
    ICharacterDomainService characters, ICharacterBusinessInventoryDomainService inventory,
    IMaterialConsumptionDomainService materials, IItemDeliveryDomainService delivery,
    ManagedEventConfigurationDomainService configurations) : IHotDealDomainService
{
    private readonly ConditionalWeakTable<SelectedSessionIdentity, HotDealQuote> nativeQuotes = new();

    public HotDealQuote? GetNativeQuote(SelectedSessionIdentity session) =>
        nativeQuotes.TryGetValue(session, out var quote) ? quote : null;

    public void SetNativeQuote(SelectedSessionIdentity session, HotDealQuote? quote)
    {
        if (quote is null) nativeQuotes.Remove(session);
        else nativeQuotes.AddOrUpdate(session, quote);
    }

    public bool Enabled => rules.Enabled;

    public bool CanShop(SelectedSessionIdentity session) => sessions.IsInWorld(session) && runtime.StandingOf(session) is not null;

    public bool CanUseNativePanel(SelectedSessionIdentity session) => rules.NativePanelEnabled && CanShop(session);

    public async ValueTask<bool> CanAccessNpcShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now, CancellationToken ct)
    {
        if (!rules.OwnsShop(npcId)) return true;
        return runtime.StandingOf(session)?.Position is { } position && rules.IsEntranceArea(position.TownId, position.AreaId)
            && await ActiveConfigurationAsync(now, ct).ConfigureAwait(false) is not null;
    }

    private async ValueTask<EventConfiguration?> ActiveConfigurationAsync(DateTimeOffset now, CancellationToken ct)
    {
        if (!Enabled) return null;
        var definition = HotDealEvent.Definition;
        var configuration = await configurations.ReadAsync(definition, ct).ConfigureAwait(false);
        var registered = configurations.Find(definition.EventId) ?? throw new InvalidOperationException("Hot Deal is not registered.");
        return await configurations.IsOpenAsync(registered, configuration, now, ct).ConfigureAwait(false) ? configuration : null;
    }

    public async ValueTask<HotDealQuote?> QuoteAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        if (await ActiveSaleAsync(now, ct).ConfigureAwait(false) is not { } sale)
            return null;
        var state = await purchases.ReadAsync(sale.ActivationId, account, day.PeriodDay(now), sale.Slot, ct).ConfigureAwait(false);
        return new(sale.Code, sale.Name, sale.Reward.ItemId, sale.Reward.Count, sale.Hearts, sale.Gold,
            sale.EndsAt.ToOffset(IDailyResetRuleService.BusinessOffset), Math.Max(0, sale.Stock - state.Sold), state.BoughtToday);
    }

    public async ValueTask<HotDealPurchase> PurchaseAsync(SelectedSessionIdentity session, string quoteCode,
        bool payGold, DateTimeOffset now, CancellationToken ct, BusinessSlot? requiredHeartSlot = null)
    {
        if (requiredHeartSlot.HasValue ? !CanUseNativePanel(session) : !CanShop(session))
            return HotDealPurchase.Refused(HotDealStatus.NotInTown);
        if (await ActiveSaleAsync(now, ct).ConfigureAwait(false) is not { } sale)
            return HotDealPurchase.Refused(HotDealStatus.Closed);
        if (!string.Equals(sale.Code, quoteCode, StringComparison.OrdinalIgnoreCase))
            return HotDealPurchase.Refused(HotDealStatus.QuoteChanged);

        var gameDay = day.PeriodDay(now);
        // The conditional insert gives all database writers one stock and quota decision.
        if (!await purchases.TryRecordAsync(sale.ActivationId, session.AccountId, gameDay, sale.Slot, sale.Stock, ct).ConfigureAwait(false))
        {
            var state = await purchases.ReadAsync(sale.ActivationId, session.AccountId, gameDay, sale.Slot, ct).ConfigureAwait(false);
            return HotDealPurchase.Refused(state.BoughtToday ? HotDealStatus.AlreadyBought : HotDealStatus.SoldOut);
        }

        int? gold = null;
        IReadOnlyList<MaterialDebit> debits = [];
        if (payGold)
        {
            gold = await characters.Get(session.CharacterId).TrySpendGoldAsync(sale.Gold, ct).ConfigureAwait(false);
            if (gold is null) throw new HotDealPaymentException();
        }
        else
        {
            var costs = await HeartCostsAsync(session, sale.HeartItemId, sale.Hearts, requiredHeartSlot, ct).ConfigureAwait(false);
            if (costs is null) throw new HotDealPaymentException();
            var payment = await materials.ConsumeAsync(session, costs, ct).ConfigureAwait(false);
            if (!payment.Success) throw new HotDealPaymentException();
            debits = payment.Debits;
        }

        await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, [sale.Reward],
            "限时特卖", ct).ConfigureAwait(false);
        return new(HotDealStatus.Success, debits, gold);
    }

    private async ValueTask<HotDealSale?> ActiveSaleAsync(DateTimeOffset now, CancellationToken ct) =>
        await ActiveConfigurationAsync(now, ct).ConfigureAwait(false) is { } configuration
            ? rules.SaleAt(now, HotDealEvent.ActivationId(configuration)) : null;

    private async ValueTask<IReadOnlyList<MaterialCost>?> HeartCostsAsync(SelectedSessionIdentity session, int itemId, int amount,
        BusinessSlot? requiredHeartSlot, CancellationToken ct)
    {
        var items = await inventory.FindCarriedItemsAsync(session.CharacterId, itemId, ct).ConfigureAwait(false);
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
            costs.Add(new(slot, itemId, count));
            amount -= count;
            if (amount == 0) return costs;
        }
        return null;
    }
}
