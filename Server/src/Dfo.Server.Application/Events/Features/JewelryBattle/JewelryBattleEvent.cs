using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal sealed class JewelryBattleEvent(IItemPlacementRuleService items, JewelryBattleOptions options)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    public static ManagedEventDefinition Definition { get; } = new(JewelryBattleView.EventId, "jewelry-battle",
        new(0, "initial", false, "宝石争夺战", "宝石争夺战", "在赛丽亚房间向卡西提交悬赏令参加。", "", "", null, null),
        SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
        [Definition.DetailedInfo(configuration, "") with { HasDetail = false }];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        try
        {
            if (await items.PlacementForAsync(JewelryBattleRules.Ticket, ct).ConfigureAwait(false)
                is not { WorldClass: ItemWorldClass.Interchangeable } ticket || !ticket.Destination.Space.IsCarriedItemSpace())
                return new("PVF 缺少可携带的宝石争夺战悬赏令。");
            if (options.FragmentDropPercent > 0
                && (await items.PlacementForAsync(JewelryBattleView.FragmentItemId, ct).ConfigureAwait(false)
                    is not { WorldClass: ItemWorldClass.Interchangeable } fragment || !fragment.Destination.Space.IsCarriedItemSpace()))
                return new("PVF 缺少可携带的悬赏令碎片。");
            if (options.RewardsEnabled)
                foreach (var id in JewelryBattleRules.RewardItems)
                    if (await items.PlacementForAsync(id, ct).ConfigureAwait(false)
                        is not { WorldClass: ItemWorldClass.Interchangeable } reward || !reward.Destination.Space.IsCarriedItemSpace())
                        return new("PVF 缺少可发放的宝石争夺战奖励。");
            return new(null);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new(error.Message);
        }
    }
}

internal sealed record JewelryBattleOptions(bool DailyTicketMail, bool RewardsEnabled, bool EnableTownNpc, int FragmentDropPercent);

internal sealed class JewelryBattleRules : IOnlineRefilledTicketRule
{
    internal const int Ticket = 490003590;
    internal const int Coin = 490003582;
    internal const int NpcId = 20208;
    internal const int DailyLimit = 5;
    internal static readonly TimeSpan Countdown = TimeSpan.FromSeconds(3);
    internal static readonly TimeSpan ReportWindow = TimeSpan.FromSeconds(100);
    private static readonly int[] CoinThresholds = [1, 30, 60, 90, 120];
    private static readonly Dictionary<int, int> Milestones = new()
    {
        [5] = 490003583, [25] = 490003584, [50] = 490003585,
        [75] = 490003586, [100] = 490003587, [120] = 490003588,
    };

    public int TicketItemId => Ticket;
    internal static IEnumerable<int> RewardItems => Milestones.Values.Prepend(Coin);
    internal static int CoinCount(uint score) => CoinThresholds.Count(threshold => score >= threshold);
    internal static int MilestoneItem(int completed) => Milestones.GetValueOrDefault(completed);

    // A21 computes the score locally. These are candidate server limits for the 90s game,
    // with 10s for countdown, UI and delivery. The limits bound payout without claiming replay validation.
    internal static bool AcceptScore(JewelryBattleRun run, TimeSpan elapsed, uint partial, uint total) =>
        elapsed >= TimeSpan.Zero && elapsed <= ReportWindow && total >= run.Score && partial <= total
        && total <= Math.Min(300, 8 + 4 * Math.Floor(elapsed.TotalSeconds));
}

internal static class JewelryBattleRegistration
{
    internal static void AddJewelryBattle(this IServiceCollection services, IConfiguration configuration)
    {
        var fragmentDropPercent = configuration.GetValue("JewelryBattle:FragmentDropPercent", 15);
        ArgumentOutOfRangeException.ThrowIfNegative(fragmentDropPercent, "JewelryBattle:FragmentDropPercent");
        ArgumentOutOfRangeException.ThrowIfGreaterThan(fragmentDropPercent, 100, "JewelryBattle:FragmentDropPercent");
        services.AddSingleton(new JewelryBattleOptions(configuration.GetValue("JewelryBattle:DailyTicketMail", true),
            configuration.GetValue("JewelryBattle:RewardsEnabled", true),
            configuration.GetValue("JewelryBattle:EnableTownNpc", false), fragmentDropPercent));
        services.AddManagedEvent<JewelryBattleEvent>();
        services.AddSingleton<JewelryBattleRules>();
        services.AddSingleton<IJewelryBattleDomainService, JewelryBattleDomainService>();
        services.AddSingleton<JewelryBattleTownNpcRuleService>();
        services.AddSingleton<IWorldDropContribution, JewelryBattleWorldDrop>();
        services.AddOnlineTicketRefill<IJewelryBattleDomainService, JewelryBattleRules>(
            "jewelry-battle.ticket-refill.selection", 4, "RefillJewelryBattleTicketOnSelection", refillOnDailyReset: false);
    }
}
