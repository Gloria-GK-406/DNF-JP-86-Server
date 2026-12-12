using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class FarmClearReward(IFarmDomainService farm) : IDungeonClearRewardContribution
{
    public int Order => 200;

    public ValueTask<ItemDeliveryReceipt?> AwardAsync(DungeonRunState run, SelectedSessionIdentity session, int settlementLevel,
        DateTimeOffset settledAt, CancellationToken ct) => farm.AwardClearAsync(run, session, settlementLevel, settledAt, ct);
}
