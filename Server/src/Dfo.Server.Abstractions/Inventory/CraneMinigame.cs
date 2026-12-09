using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Inventory;

public sealed record CranePrize(ushort Index, int ItemId, short Count, double ViewWeight, double PickPercent);
public sealed record CraneDefinition(int CoinId, int CoinCost, IReadOnlyList<NpcShopMaterialCost> ExchangeMaterials,
    IReadOnlyList<CranePrize> Prizes);

public interface ICraneMinigameDefinitionSource
{
    CraneDefinition Read();
}

public sealed record CraneExchange(byte Index, int CoinId, NpcShopMaterialCost Cost);

public interface ICraneExchangeRuleService
{
    CraneExchange? Exchange();
    CraneExchange? ExchangeForShop(int npcId, int shopId);
    bool RestrictsShopAccess(int npcId, int shopId, TownAreaKey? area);
}

public sealed record CraneStartResult(MaterialDebit Debit, IReadOnlyList<CranePrize> Board);
public sealed record CranePickupResult(int ItemId, short Count);
public readonly record struct CranePickupAttempt(CranePickupResult? Prize, bool Superseded = false);

public interface ICraneMinigameDomainService
{
    byte? ReadExchangeIndex();
    ValueTask<CraneStartResult?> StartAsync(SelectedSessionIdentity session, BusinessSlot source, CancellationToken ct);
    ValueTask<CranePickupAttempt> PickupAsync(SelectedSessionIdentity session, ushort prizeIndex, uint itemId, CancellationToken ct);
}
