using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.Events;

/// <summary>The training shop still lists the legacy coin; the current training coin pays in its place.</summary>
internal sealed class AdventurerTrainingCoinPrice : INpcShopPriceContribution
{
    public int NpcId => IAdventurerTrainingDomainService.ShopNpc;
    public int ShopId => 175;

    public int? AlternativeMaterial(int materialItemId) =>
        materialItemId == IAdventurerTrainingDomainService.LegacyCoinItem ? IAdventurerTrainingDomainService.CoinItem : null;
}
