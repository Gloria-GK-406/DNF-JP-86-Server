using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class TreasureCityExchange(IContentGate gate,
    IOnlineCharacterRuntimeDomainService onlineCharacters)
{
    internal async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, int? shopId,
        DateTimeOffset now, CancellationToken ct) => !TreasureCityRuleService.UsesExchangeShop(npcId, shopId)
        || (TreasureCityRuleService.MatchesExchangeShop(npcId, shopId)
            && onlineCharacters.StandingOf(session)?.Position is { } position
            && TreasureCityRuleService.IsExchangeArea(position.TownId, position.AreaId)
            && await gate.IsAvailableAsync(GatedContent.Dungeon(TreasureCityRuleService.DungeonId), now, ct).ConfigureAwait(false));
}
