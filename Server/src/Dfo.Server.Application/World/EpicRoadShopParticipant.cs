using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.World;

/// <summary>The Epic Road merchant sells at its gate while the road is open. A count query asks about the merchant's own shop.</summary>
internal sealed class EpicRoadShopParticipant(IEpicRoadAccessDomainService epicRoad, IOnlineCharacterRuntimeDomainService online)
    : INpcShopParticipant
{
    public IReadOnlyCollection<int> NpcIds => [IEpicRoadDomainService.ShopNpcId];
    public IReadOnlyCollection<int> ShopIds => [IEpicRoadDomainService.ShopId];

    public async ValueTask<bool> AdmitsAsync(NpcShopVisit visit, CancellationToken ct) =>
        EpicRoadRuleService.ShopLocationAllows(visit.NpcId, visit.ShopId ?? IEpicRoadDomainService.ShopId,
            online.StandingOf(visit.Session)?.Area) is true
        && await epicRoad.IsOpenAsync(visit.At, ct).ConfigureAwait(false);
}
