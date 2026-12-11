using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class FriendshipHellRuleService(IItemPlacementRuleService items)
{
    internal const int CoinItemId = 490000707;
    private const int SoloCoinCost = 8;
    private const int ClearCoinReward = 1;

    /// <summary>Coins join the hell tickets; a party of two or more accounts pays half the coins and invitations.</summary>
    public HellEntryOffer Offer(IReadOnlyList<DungeonRunParticipant> party)
    {
        var discount = HasMultipleAccounts(party.Select(member => member.AccountId));
        return new(new(CoinItemId, discount ? SoloCoinCost / 2 : SoloCoinCost), HalvesInvitations: discount);
    }

    public async ValueTask<bool> HasUsableCoinAsync(CancellationToken ct) =>
        await items.PlacementForAsync(CoinItemId, ct).ConfigureAwait(false) is
            { WorldClass: ItemWorldClass.Interchangeable, Destination.Space: BusinessInventorySpace.Material };

    /// <summary>Each account in a party that entered at the party price and defeated the hell party earns one coin.</summary>
    public ItemDeliveryGrant? ClearReward(DungeonRunState run, AccountId account, CharacterId character)
    {
        if (run.Layout.Mode is not DungeonRunMode.Hell { Plan.Offer: { HalvesInvitations: true, Alternative.ItemId: CoinItemId } }
            || run.Layout.IsPractice || !run.ClearOpen || !run.HellPartyDefeated
            || !HasMultipleAccounts(run.ClearParticipants.Select(member => member.AccountId))
            || !run.ClearParticipants.Any(member => member.CharacterId == character && member.AccountId == account))
            return null;

        return new(CoinItemId, ClearCoinReward);
    }

    private static bool HasMultipleAccounts(IEnumerable<AccountId> accounts) => accounts.Distinct().Take(2).Count() == 2;
}
