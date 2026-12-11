using Dfo.Server.Abstractions.World;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.Events;

public sealed class LuckyBalloonEvent(IItemPlacementRuleService items, LuckyBalloonRuleService rules) :
    IManagedEventDeclaration, IManagedEventParameters, IManagedEventActivationCheck,
    IManagedEventDynamicSurface
{
    internal const int WeeklyResetLimit = 3;
    internal const int CoinItemId = 490002056;
    internal const int ShopNpcId = 20176;
    private const ushort ShopVisibilityEventId = 10002;
    public static ManagedEventDefinition Definition { get; } = new(2356, "lucky-balloon",
        new(0, "initial", false, "8周年幸运气球", "幸运气球", "击败推荐地下城的怪物可获得飞镖礼盒。打完一种颜色获得周年硬币。",
            "", "", null, null), SupportsNewSeason: true)
    {
        Deployment = new("LuckyBalloon") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
        Calendar = [
            new() { LinkKey = "lucky balloon/0/0" },
            new() { ClientEventId = ShopVisibilityEventId, HasDetail = false },
        ],
    };

    public ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        rules.ReadEntranceNpcsAsync(townId, areaId, ct);

    public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared) =>
    [
        declared[0] with
        {
            ClientSettings = [490002058, 490002059, 490002060, 490002061, WeeklyResetLimit,
                (uint)LuckyBalloonParameters.Parse(configuration.Parameters).ClearsPerReset, 1],
        },
        declared[1],
    ];

    public JsonElement ConfigureParameters(JsonElement? submitted) =>
        JsonSerializer.SerializeToElement(LuckyBalloonParameters.Parse(submitted), LuckyBalloonParameters.Json);

    public JsonElement? DescribeParameters(EventConfiguration configuration) => ConfigureParameters(configuration.Parameters);

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState, CancellationToken ct)
    {
        var reward = LuckyBalloonParameters.Parse(configuration.Parameters);
        return new(await reward.RewardAvailableAsync(items, ct).ConfigureAwait(false)
            ? null : "幸运气球奖品须为可邮寄的堆叠物品。");
    }
}

internal sealed record LuckyBalloonParameters
{
    internal static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public int MonsterBoxPercent { get; init; } = 15;
    public int EliteBoxPercent { get; init; } = 35;
    public int BossBoxPercent { get; init; } = 100;
    public int DailyBoxLimit { get; init; } = 64;
    public int ClearsPerReset { get; init; } = 30;
    public int RewardItemId { get; init; } = LuckyBalloonEvent.CoinItemId;
    public int RewardCountPerColor { get; init; } = 2;

    // Accept persisted first-version parameters when opening an existing test database.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DartsPerColorPerClear { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DailyDartClears { get; init; }

    internal async ValueTask<bool> RewardAvailableAsync(IItemPlacementRuleService items, CancellationToken ct) =>
        (await items.PlacementForAsync(RewardItemId, ct).ConfigureAwait(false))?.WorldClass == ItemWorldClass.Interchangeable;

    internal static LuckyBalloonParameters Parse(JsonElement? input)
    {
        LuckyBalloonParameters parameters;
        try
        {
            parameters = input is { } json
                ? json.Deserialize<LuckyBalloonParameters>(Json) ?? throw new JsonException()
                : new();
        }
        catch (JsonException error)
        {
            throw new ArgumentException("幸运气球参数须为有效 JSON 对象。", error);
        }
        if (parameters.MonsterBoxPercent is < 0 or > 100 || parameters.EliteBoxPercent is < 0 or > 100
            || parameters.BossBoxPercent is < 0 or > 100 || parameters.DailyBoxLimit is < 1 or > 256
            || parameters.ClearsPerReset is < 1 or > 100 || parameters.RewardItemId <= 0
            || parameters.RewardCountPerColor is < 1 or > 100)
            throw new ArgumentException("幸运气球次数或奖励参数超出范围。");
        return parameters with { DartsPerColorPerClear = null, DailyDartClears = null };
    }
}

internal static class LuckyBalloonRegistration
{
    internal static IServiceCollection AddLuckyBalloon(this IServiceCollection services)
    {
        services.AddManagedEvent<LuckyBalloonEvent>();
        services.AddSingleton<LuckyBalloonRuleService>();
        services.AddSingleton<ILuckyBalloonDomainService, LuckyBalloonDomainService>();
        services.AddSingleton<IWorldDropContribution, LuckyBalloonWorldDrop>();
        services.AddStackableUseParticipant<LuckyBalloonBoxUse>();
        services.AddNpcShopParticipant<ILuckyBalloonDomainService>([LuckyBalloonEvent.ShopNpcId], [],
            (balloon, visit, ct) => balloon.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddManagedEventClearProgress<LuckyBalloonEvent, LuckyBalloonClearSubscriber>();
        return services;
    }
}
