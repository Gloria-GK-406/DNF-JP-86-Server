using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class HugePumpkinClearReward(IHugePumpkinDomainService pumpkin) : IDungeonClearRewardContribution
{
    // Listed ahead of the farm's cotton (200) on the result screen.
    public int Order => 100;

    public ValueTask<ItemDeliveryReceipt?> AwardAsync(DungeonRunState run, SelectedSessionIdentity session, int settlementLevel,
        DateTimeOffset settledAt, CancellationToken ct) => pumpkin.AwardClearAsync(run, session, settlementLevel, settledAt, ct);
}
