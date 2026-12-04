using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.World;

internal sealed class FriendshipHellEvent(IItemPlacementRuleService items)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    internal const int CoinItemId = 490000707;
    private const int SoloCoinCost = 8;
    private const int ClearCoinReward = 1;

    public static ManagedEventDefinition Definition { get; } = new(2526, "friendship-hell",
        new(0, "initial", false, "友情深渊", "友情深渊",
            "从地图选择界面挑战深渊。可用8枚活动硬币入场，组队时硬币和邀请函减半（向上取整）。组队击败深渊敌人并完成副本结算后，每人获得1枚硬币。", "", "", null, null),
        SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        new(await items.PlacementForAsync(CoinItemId, ct).ConfigureAwait(false) is
            { WorldClass: ItemWorldClass.Interchangeable, Destination.Space: BusinessInventorySpace.Material }
            ? null : "当前内容档案缺少可用的友情深渊硬币。");

    internal static IReadOnlyList<HellTicketAlternative> EntryTickets(
        HellDungeonDefinition rules, IReadOnlyList<HellTicketAlternative> standard, bool party)
    {
        if (standard.Count == 0) return standard;
        // The standard entry rules put the free passes before all invitation choices.
        var passCount = rules.FreePasses.Count(ticket => ticket.ItemId > 0 && ticket.Count > 0);
        return [.. standard.Take(passCount), new(CoinItemId, party ? SoloCoinCost / 2 : SoloCoinCost),
            .. standard.Skip(passCount).Select(ticket => party ? ticket with { Count = (ticket.Count + 1) / 2 } : ticket)];
    }

    internal static async ValueTask GrantClearAsync(IItemDeliveryDomainService delivery, AccountId account,
        CharacterId character, DungeonRunState run, CancellationToken ct)
    {
        if (run.Layout.Mode is not DungeonRunMode.Hell { Plan.FriendshipParty: true }
            || run.Layout.IsPractice || !run.ClearOpen || !run.HellPartyDefeated
            || run.ClearParticipants.Select(member => member.AccountId).Distinct().Take(2).Count() < 2
            || !run.ClearParticipants.Any(member => member.CharacterId == character && member.AccountId == account))
            return;

        await delivery.DeliverAsync(account, character, [new(CoinItemId, ClearCoinReward)], "友情深渊通关",
            ct, ItemDeliveryMode.MailOnly, new(null, $"friendship-hell:{run.RunId.Value:N}:{character.Value}"))
            .ConfigureAwait(false);
    }
}
