using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

public sealed class SeriaDecorationEvent(IItemPlacementDefinitionSource items,
    ISeriaDecorationPersistence progress) : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventInfoContribution,
    IManagedEventConfigurationConstraint, IManagedEventSeasonReset
{
    public const int EventId = 3519;
    public const int MaterialId = 10000075;
    public const int MaxStage = 9;
    public static ManagedEventDefinition Definition { get; } = new(EventId, "seria-decoration",
        new(0, "initial", false, "赛丽亚房间装饰", "房间装饰", "活动期间每天登录收取一件材料，装饰九次后可收到两顶蛋糕帽。", "", "", null, null),
        SupportsNewSeason: true)
    {
        DefaultNewSeasonDurationDays = 21,
    };

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        var item = await items.GetAsync(MaterialId, ct).ConfigureAwait(false);
        if (item is not { WorldClass: ItemWorldClass.Interchangeable }
            || item.Destination.Space is not (BusinessInventorySpace.Consumable or BusinessInventorySpace.Material)
            || item.Lifetime.IsLimited)
            return new("当前 PVF 缺少可入包的周年装饰材料。");
        if (configuration.EndsAt is { } end && end.ToUnixTimeSeconds() > int.MaxValue)
            return new("活动结束时间超出材料期限可表达范围。");
        if (!prepareState) return new(null);
        foreach (var (limited, permanent) in SeriaDecorationRewards.ByFamily.Values)
        {
            if (await items.GetAsync(limited, ct).ConfigureAwait(false) is not { WorldClass: ItemWorldClass.Avatar, Lifetime: { Days: 7, AbsoluteExpiration: 0, DailyDelete: false } }
                || await items.GetAsync(permanent, ct).ConfigureAwait(false) is not { WorldClass: ItemWorldClass.Avatar, Lifetime.IsLimited: false })
                return new($"周年装饰的限时或永久蛋糕帽模板不可用（{limited}/{permanent}）。");
        }
        // The framework uses non-null state to tell a previously activated period from a first-use schedule.
        return new(null, JsonSerializer.SerializeToElement(true));
    }

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt,
        DateTimeOffset endsAt, CancellationToken ct)
    {
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt)
            && await progress.HasProgressAsync(current.SeasonId, ct).ConfigureAwait(false))
            throw new ArgumentException("已发放的装饰材料具有本期时限，请新建期次以调整活动日期。");
    }

    public ValueTask ResetSeasonAsync(CancellationToken ct) => progress.ClearAsync(ct);
}
