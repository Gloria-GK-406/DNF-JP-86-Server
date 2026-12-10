using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;

namespace Dfo.Server.Application.Inventory;

/// <summary>The crane coin exchange sells only in the crane's town area; the shop's other NPCs are unaffected.</summary>
internal sealed class CraneShopParticipant(ICraneExchangeRuleService crane, IOnlineCharacterRuntimeDomainService online)
    : INpcShopParticipant
{
    public IReadOnlyCollection<int> NpcIds => [];
    public IReadOnlyCollection<int> ShopIds => [CraneMinigameRuleService.ExchangeShopId];

    public ValueTask<bool> AdmitsAsync(NpcShopVisit visit, CancellationToken ct) => ValueTask.FromResult(
        visit.ShopId is not { } shopId || !crane.RestrictsShopAccess(visit.NpcId, shopId, online.StandingOf(visit.Session)?.Area));
}
