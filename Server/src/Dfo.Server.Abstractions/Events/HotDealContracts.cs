using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public sealed record HotDealAvailability(int Sold, bool BoughtToday);
public sealed record HotDealQuote(string Code, string Name, int ItemId, int Quantity, int Hearts, int Gold,
    DateTimeOffset EndsAt, int Remaining, bool BoughtToday);
public enum HotDealStatus { Success, NotInTown, Closed, QuoteChanged, AlreadyBought, SoldOut, InsufficientFunds, Failed }

public sealed record HotDealPurchase(HotDealStatus Status, IReadOnlyList<MaterialDebit> Debits, int? GoldBalance = null)
{
    public static HotDealPurchase Refused(HotDealStatus status) => new(status, []);
}

public interface IHotDealDomainService
{
    bool Enabled { get; }
    bool CanShop(SelectedSessionIdentity session);
    bool CanUseNativePanel(SelectedSessionIdentity session);
    ValueTask<bool> CanAccessNpcShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now, CancellationToken ct);
    ValueTask<HotDealQuote?> QuoteAsync(AccountId account, DateTimeOffset now, CancellationToken ct);
    HotDealQuote? GetNativeQuote(SelectedSessionIdentity session);
    void SetNativeQuote(SelectedSessionIdentity session, HotDealQuote? quote);
    ValueTask<HotDealPurchase> PurchaseAsync(SelectedSessionIdentity session, string quoteCode, bool payGold,
        DateTimeOffset now, CancellationToken ct, BusinessSlot? requiredHeartSlot = null);
}

public interface IHotDealPurchaseStore
{
    ValueTask<HotDealAvailability> ReadAsync(string activationId, AccountId account, DateOnly gameDay, long slot, CancellationToken ct);
    ValueTask<bool> TryRecordAsync(string activationId, AccountId account, DateOnly gameDay, long slot, int stock, CancellationToken ct);
}

/// <summary>The reserved purchase must roll back before this refusal can be reported.</summary>
public sealed class HotDealPaymentException() : InvalidOperationException("Hot Deal payment was refused.");
