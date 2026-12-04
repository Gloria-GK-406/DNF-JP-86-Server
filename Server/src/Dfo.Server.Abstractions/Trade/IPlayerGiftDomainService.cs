using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Trade;

/// <summary>Transfers a one-way gift in the caller's writable transaction.</summary>
public interface IPlayerGiftDomainService
{
    ValueTask<bool> GiftAsync(SelectedSessionIdentity giver, SelectedSessionIdentity receiver,
        int gold, TradeSource material, int quantity, CancellationToken ct);
}
