using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Events;

public sealed class SeriaDecorationEvent(IItemPlacementDefinitionSource items, SeriaDecorationOptions options,
    ISeriaDecorationPersistence progress) : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventInfoContribution,
    IManagedEventConfigurationConstraint
{
    public const int EventId = 3519;
    public const int MaterialId = 10000075;
    public const int MaxStage = 9;
    public static ManagedEventDefinition Definition { get; } = new(EventId, "seria-decoration",
        new(0, "initial", false, "赛丽亚房间装饰", "房间装饰", "在赛丽亚房间输入 !deco 查看活动。", "", "", null, null),
        SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        if (options.DailyMaterials is < 1 or > MaxStage || options.RewardGold < 0)
            return new("装饰每日材料须为 1–9，完工奖励金币须为非负整数。");
        var item = await items.GetAsync(MaterialId, ct).ConfigureAwait(false);
        if (item is not { WorldClass: ItemWorldClass.Interchangeable }
            || item.Destination.Space is not (BusinessInventorySpace.Consumable or BusinessInventorySpace.Material))
            return new("当前 PVF 缺少可入包的周年装饰材料。");
        if (configuration.EndsAt is { } end && end.ToUnixTimeSeconds() > int.MaxValue)
            return new("活动结束时间超出材料期限可表达范围。");
        return new(null);
    }

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt,
        DateTimeOffset endsAt, CancellationToken ct)
    {
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt)
            && await progress.HasProgressAsync(current.SeasonId, ct).ConfigureAwait(false))
            throw new ArgumentException("已发放的装饰材料具有本期时限，请新建期次以调整活动日期。");
    }
}

public sealed record SeriaDecorationOptions(int DailyMaterials, int RewardGold)
{
    internal static SeriaDecorationOptions Read(IConfiguration configuration) =>
        new(configuration.GetValue("SeriaDecoration:DailyMaterials", 1),
            configuration.GetValue("SeriaDecoration:RewardGold", 10_000));
}
