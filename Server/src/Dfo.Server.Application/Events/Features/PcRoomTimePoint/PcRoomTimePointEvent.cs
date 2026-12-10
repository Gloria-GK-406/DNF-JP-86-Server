using System.Globalization;
using System.Text.Json;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class PcRoomTimePointEligibility(IServerConfigService configuration) : IPcRoomTimePointEligibility
{
    private readonly HashSet<int> eligible = configuration.GetConfig<string>("PcRoomTimePoint:EligibleAccountIds")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(id => int.Parse(id, NumberStyles.None, CultureInfo.InvariantCulture)).ToHashSet();

    public bool IsEligible(AccountId account) => account.Value > 0 && eligible.Contains(account.Value);
}

internal sealed class PcRoomTimePointEvent(PcRoomTimePointRuleService rules, IPcRoomTimePointPersistence progress)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventConfigurationConstraint
{
    public static ManagedEventDefinition Definition { get; } = new(228, "pcroom-time-point",
        new(0, "initial", false, "累积在线得好礼", "累积在线",
            "同账号每天在游戏内累计在线 30、60、120、180 分钟，可在左上角活动窗口分别领取奖励。当天达到第 4 阶段记 1 次，累计 5、10、15、20 次可领额外奖励。奖励发至邮箱。",
            "", "", null, null), true);

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => rules.CheckAvailabilityAsync(configuration, prepareState, ct);

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt, DateTimeOffset endsAt,
        CancellationToken ct)
    {
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt) && await progress.HasProgressAsync(current.SeasonId, ct))
            throw new ArgumentException("本期已有玩家进度。改期请新建期次。");
    }
}

internal sealed class PcRoomTimePointRuleService(IPcRoomTimePointDefinitionSource source, IItemPlacementRuleService items)
{
    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        try
        {
            var rules = source.Read();
            Validate(rules.Daily, 18000000);
            Validate(rules.Period, 365);
            var serialized = JsonSerializer.SerializeToElement(rules);
            if (configuration.State is { } frozen && !JsonElement.DeepEquals(frozen, serialized))
                return new("当前 PVF 与本期规则不同。请恢复原 PVF 或明确新建期次。");
            if (prepareState)
                foreach (var reward in rules.Daily.Concat(rules.Period))
                    if (await items.PlacementForAsync(reward.ItemId, ct) is not { WorldClass: ItemWorldClass.Interchangeable })
                        return new($"活动奖励 {reward.ItemId} 无可用的堆叠道具投递规则。");

            return new(null, prepareState ? serialized : null);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new(error.Message);
        }
    }

    private static void Validate(PcRoomTimePointReward[] rewards, int limit)
    {
        if (rewards.Length is < 1 or > 4) throw new InvalidDataException("活动必须有一至四档奖励。");
        var previous = 0;
        foreach (var reward in rewards)
        {
            if (reward.Required <= previous || reward.Required > limit || reward.ItemId <= 0 || reward.Count <= 0)
                throw new InvalidDataException("活动档位阈值或奖励无效。");
            previous = reward.Required;
        }
    }
}
