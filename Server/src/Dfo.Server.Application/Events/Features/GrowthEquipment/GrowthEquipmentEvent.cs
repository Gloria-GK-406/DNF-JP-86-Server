using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

public sealed class GrowthEquipmentEvent : IManagedEventDeclaration, IManagedEventInfoContribution,
    IManagedEventActivationCheck, IManagedEventConfigurationConstraint, IManagedEventParameters
{
    private readonly GrowthEquipmentRuleService rules;
    private readonly IGrowthEquipmentPersistence progress;

    public GrowthEquipmentEvent(GrowthEquipmentRuleService rules, IGrowthEquipmentPersistence progress)
        => (this.rules, this.progress) = (rules, progress);

    public static ManagedEventDefinition Definition { get; } = new(2105, "growth-equipment",
        new(0, "initial", false, "灵跃武器活动", "灵跃武器",
            "鬼剑士领取灵跃短剑。穿戴通关推荐地下城积攒点数，回城卸下短剑后可强化和永久化。",
            "", "", null, null) { Parameters = JsonSerializer.SerializeToElement(new GrowthEquipmentParameters()) },
        SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public JsonElement ConfigureParameters(JsonElement? submitted)
    {
        if (submitted is null) return JsonSerializer.SerializeToElement(new GrowthEquipmentParameters());
        if (submitted is not { ValueKind: JsonValueKind.Object } value
            || value.EnumerateObject().ToArray() is not [{ Name: "pointsPerClear", Value: var points }]
            || points.ValueKind != JsonValueKind.Number || !points.TryGetInt32(out var gain) || gain is < 1 or > 200)
            throw new ArgumentException("每次通关点数须为 1 到 200 之间的整数。");
        return JsonSerializer.SerializeToElement(new GrowthEquipmentParameters(gain));
    }

    public JsonElement? DescribeParameters(EventConfiguration configuration) => configuration.Parameters;

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        if (configuration.EndsAt?.ToUnixTimeSeconds() > int.MaxValue)
            return new("活动结束时间超出装备期限字段范围。");
        try
        {
            if (!await rules.HasWeaponPairAsync(ct).ConfigureAwait(false)) return new("缺少可投递的灵跃短剑模板。");
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new($"无法读取灵跃短剑模板。{error.Message}");
        }
        return new(null);
    }

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt,
        DateTimeOffset endsAt, CancellationToken ct)
    {
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt)
            && await progress.HasProgressAsync(current.SeasonId, ct).ConfigureAwait(false))
            throw new ArgumentException("已有装备采用本期截止时间，改期请新建期次。");
    }

    internal static GrowthEquipmentParameters Parameters(EventConfiguration configuration) =>
        configuration.Parameters?.Deserialize<GrowthEquipmentParameters>() ?? new();

    internal static IServiceCollection Register(IServiceCollection services)
    {
        services.TryAddSingleton<GrowthEquipmentRuleService>();
        services.AddManagedEvent<GrowthEquipmentEvent>();
        services.TryAddSingleton<IGrowthEquipmentDomainService, GrowthEquipmentDomainService>();
        return services;
    }
}

internal sealed record GrowthEquipmentParameters([property: JsonPropertyName("pointsPerClear")] int PointsPerClear = 5);

public sealed class GrowthEquipmentRuleService(IItemPlacementRuleService items, IDungeonDefinitionSource dungeons)
{
    // The paired 2013 templates are verified in the 10002509 conversion table.
    internal const int TemporaryWeapon = 100330502;
    internal const int PermanentWeapon = 100330538;
    internal const int SwordmanJob = 0;
    internal const int MinimumLevel = 20;
    internal const int DailyLimit = 5;
    internal const int PointLimit = 200;
    internal const int ReinforcementCost = 5;
    internal const byte ReinforcementLevel = 11;

    internal async ValueTask<bool> HasWeaponPairAsync(CancellationToken ct) =>
        await items.PlacementForAsync(TemporaryWeapon, ct).ConfigureAwait(false) is { WorldClass: ItemWorldClass.Equipment } starter
        && await items.PlacementForAsync(PermanentWeapon, ct).ConfigureAwait(false) is
            { WorldClass: ItemWorldClass.Equipment, Lifetime.IsLimited: false } permanent
        && !starter.Lifetime.IsLimited && starter.ItemKind == permanent.ItemKind && starter.Traits == permanent.Traits
        && await items.WornSlotForAsync(TemporaryWeapon, ct).ConfigureAwait(false) == EquipmentGrowthDomainService.WeaponSlot
        && await items.WornSlotForAsync(PermanentWeapon, ct).ConfigureAwait(false) == EquipmentGrowthDomainService.WeaponSlot;

    internal async ValueTask<bool> RecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);
}
