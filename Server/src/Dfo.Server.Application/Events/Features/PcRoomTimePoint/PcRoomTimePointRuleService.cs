using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class PcRoomTimePointRuleService(IPcRoomTimePointDefinitionSource source, IItemPlacementRuleService items,
    IServerConfigService configuration) : IPcRoomTimePointEligibility
{
    private readonly FrozenSet<int> eligible = configuration.GetConfig<string>("PcRoomTimePoint:EligibleAccountIds")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(id => int.Parse(id, NumberStyles.None, CultureInfo.InvariantCulture)).ToFrozenSet();

    public bool IsEligible(AccountId account) => account.Value > 0 && eligible.Contains(account.Value);

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        try
        {
            var (rule, snapshot) = ReadDefinition(configuration.State);
            if (prepareState)
                foreach (var reward in rule.Daily.Concat(rule.Period))
                    if (await items.PlacementForAsync(reward.ItemId, ct) is not { WorldClass: ItemWorldClass.Interchangeable })
                        return new($"活动奖励 {reward.ItemId} 无可用的堆叠道具投递规则。");

            return new(null, prepareState ? snapshot : null);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new(error.Message);
        }
    }

    internal PcRoomTimePointRule? Effective(JsonElement frozen)
    {
        try { return ReadDefinition(frozen).Rule; }
        catch (Exception error) when (error is not OperationCanceledException) { return null; }
    }

    private (PcRoomTimePointRule Rule, JsonElement Snapshot) ReadDefinition(JsonElement? frozen)
    {
        var definition = source.Read();
        Validate(definition.Daily, 18000000);
        Validate(definition.Period, 365);
        var snapshot = JsonSerializer.SerializeToElement(definition);
        if (frozen is { } state && !JsonElement.DeepEquals(state, snapshot))
            throw new InvalidDataException("当前 PVF 与本期规则不同。请恢复原 PVF 或明确新建期次。");
        return (new([.. definition.Daily], [.. definition.Period]), snapshot);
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

internal sealed record PcRoomTimePointRule(ImmutableArray<PcRoomTimePointReward> Daily, ImmutableArray<PcRoomTimePointReward> Period)
{
    internal int DailyLimit => Daily[^1].Required;

    internal PcRoomTimePointReward? Claimable(PcRoomTimePointRequest request, PcRoomTimePointProgress progress)
    {
        var (stages, value, claimed) = request.Action switch
        {
            PcRoomTimePointAction.Daily => (Daily, progress.DailyMilliseconds, progress.DailyClaimed),
            PcRoomTimePointAction.Period => (Period, (long)progress.CompletedDays, progress.PeriodClaimed),
            _ => (ImmutableArray<PcRoomTimePointReward>.Empty, 0L, (byte)0),
        };

        if ((uint)request.Index >= (uint)stages.Length || value < stages[request.Index].Required
            || (claimed & (1 << request.Index)) != 0) return null;
        return stages[request.Index];
    }

    internal PcRoomTimePointState Project(PcRoomTimePointProgress progress)
    {
        uint gray = 0;
        for (var index = 0; index < Period.Length; index++)
            if (progress.CompletedDays >= Period[index].Required && (progress.PeriodClaimed & (1 << index)) != 0)
                gray |= 1u << index;

        return new((uint)(progress.DailyMilliseconds / 1000), progress.CompletedDays, progress.DailyClaimed, gray);
    }
}
