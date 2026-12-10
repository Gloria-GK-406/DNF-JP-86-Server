using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed record CraneMinigameOptions(bool Enabled, byte ExchangeIndex);

internal sealed class CraneMinigameRuleService(CraneMinigameOptions options, ICraneMinigameDefinitionSource source,
    IItemPlacementRuleService placements) : ICraneExchangeRuleService
{
    internal const int BoardSize = 6;
    // Settlement grace, not a cooldown. The client may finish a miss locally before this expires.
    internal static readonly TimeSpan RoundLifetime = TimeSpan.FromSeconds(30);
    internal const int ExchangeNpcId = 79;
    internal const int ExchangeShopId = 60;

    internal static bool AllowsArea(TownAreaKey? area) => area is { TownId: 14, AreaId: 0 };
    internal static bool AllowsLevel(byte? level) => level is >= 79;

    public bool RestrictsShopAccess(int npcId, int shopId, TownAreaKey? area) =>
        ExchangeForShop(npcId, shopId) is not null && !AllowsArea(area);

    public CraneExchange? ExchangeForShop(int npcId, int shopId) => npcId == ExchangeNpcId && shopId == ExchangeShopId ? Exchange() : null;

    public CraneExchange? Exchange()
    {
        if (!options.Enabled) return null;
        var definition = source.Read();
        if (options.ExchangeIndex >= definition.ExchangeMaterials.Count)
            throw new InvalidOperationException("CraneMinigame:ExchangeIndex is outside the PVF exchange table.");
        return new(options.ExchangeIndex, definition.CoinId, definition.ExchangeMaterials[options.ExchangeIndex]);
    }

    internal async ValueTask<(CraneDefinition Definition, CranePrize[] Board)?> CreateBoardAsync(
        IReadOnlyDictionary<ushort, DateTimeOffset> retired, CancellationToken ct)
    {
        if (Exchange() is null) return null;
        var definition = source.Read();
        var available = new List<CranePrize>();
        foreach (var prize in definition.Prizes)
        {
            if (!retired.ContainsKey(prize.Index) && prize.ViewWeight > 0
                && await placements.PlacementForAsync(prize.ItemId, ct).ConfigureAwait(false) is
                { WorldClass: ItemWorldClass.Equipment or ItemWorldClass.Interchangeable, Destination.Space: not BusinessInventorySpace.VirtualResource })
                available.Add(prize);
        }
        if (available.Count < BoardSize) return null;

        var board = new CranePrize[BoardSize];
        for (var position = 0; position < board.Length; position++)
        {
            var roll = Random.Shared.NextDouble() * available.Sum(prize => prize.ViewWeight);
            var index = 0;
            for (; index < available.Count - 1; index++)
            {
                roll -= available[index].ViewWeight;
                if (roll < 0) break;
            }
            board[position] = available[index];
            available.RemoveAt(index);
        }
        return (definition, board);
    }

    internal static bool Hit(CranePrize prize) => Random.Shared.NextDouble() * 100 < prize.PickPercent;
}
