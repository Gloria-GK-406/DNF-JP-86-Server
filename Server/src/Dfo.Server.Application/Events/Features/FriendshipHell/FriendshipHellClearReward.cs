using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

/// <summary>The coin goes by mail, so the result screen shows nothing for it.</summary>
internal sealed class FriendshipHellClearReward(FriendshipHellRuleService rules, IItemDeliveryDomainService delivery)
    : IDungeonClearRewardContribution
{
    public int Order => 300;

    public async ValueTask<ItemDeliveryReceipt?> AwardAsync(DungeonRunState run, SelectedSessionIdentity session,
        int settlementLevel, DateTimeOffset settledAt, CancellationToken ct)
    {
        if (rules.ClearReward(run, session.AccountId, session.CharacterId) is { } grant)
            await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, [grant], "友情深渊通关", ct,
                new(null, $"friendship-hell:{run.RunId.Value:N}:{session.CharacterId.Value}")).ConfigureAwait(false);
        return null;
    }
}
