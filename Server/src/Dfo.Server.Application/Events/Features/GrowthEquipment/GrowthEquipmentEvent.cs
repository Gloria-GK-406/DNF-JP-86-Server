using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

public sealed class GrowthEquipmentEvent : IManagedEventDeclaration,
    IManagedEventActivationCheck, IManagedEventConfigurationConstraint, IManagedEventParameters
{
    public const string ScoreRefreshKind = "score";

    private readonly GrowthEquipmentRuleService rules;
    private readonly IGrowthEquipmentPersistence progress;

    public GrowthEquipmentEvent(GrowthEquipmentRuleService rules, IGrowthEquipmentPersistence progress)
        => (this.rules, this.progress) = (rules, progress);

    public static ManagedEventDefinition Definition { get; } = new(2105, "growth-equipment",
        new(0, "initial", false, "灵跃武器活动", "灵跃武器",
            "每个账号每期可通过邮件领取一次灵跃武器自选礼盒。积攒灵跃点数后，可兑换通过邮件发放的强化券和时限变更券。",
            "", "", null, null) { Parameters = JsonSerializer.SerializeToElement(new GrowthEquipmentParameters()) },
        SupportsNewSeason: true)
    {
        Calendar = [new()],
    };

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
            if (!await rules.HasRewardContentAsync(ct).ConfigureAwait(false)) return new("缺少灵跃自选礼盒、兑换券或武器配对。");
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new($"无法读取灵跃武器活动素材。{error.Message}");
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

    internal static IServiceCollection Register(IServiceCollection services)
    {
        services.TryAddSingleton<GrowthEquipmentRuleService>();
        services.AddManagedEvent<GrowthEquipmentEvent>();
        services.AddManagedEventClearProgress<GrowthEquipmentEvent, GrowthEquipmentClearSubscriber>();
        services.TryAddSingleton<IGrowthEquipmentDomainService, GrowthEquipmentDomainService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPackageOpeningParticipant, GrowthEquipmentOpeningParticipant>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IEquipmentReinforcementParticipant, GrowthEquipmentReinforcement>());
        services.AddDomainSubscriber<CharacterLevelChanged, GrowthEquipmentLevelSubscriber>(
            "growth-equipment.level", DomainEventDeliveryPolicy.Reliable);
        services.AddDomainEvent<GrowthEquipmentScoreChanged>("growth-equipment.score-changed", 1);
        services.AddDomainSubscriber<GrowthEquipmentScoreChanged, GrowthEquipmentScoreNotificationSubscriber>(
            "growth-equipment.score-notification", DomainEventDeliveryPolicy.LiveOnly);
        return services;
    }
}

internal sealed record GrowthEquipmentParameters([property: JsonPropertyName("pointsPerClear")] int PointsPerClear = 1);

internal sealed record GrowthEquipmentRedemption(int CouponItemId, GrowthEquipmentProgress Progress);

public sealed class GrowthEquipmentRuleService(IItemPlacementRuleService items, IDungeonDefinitionSource dungeons,
    IPackageOpeningRuleService packages, IEquipmentReinforcementDefinitionSource reinforcement,
    IStackableActionDefinitionSource stackables)
{
    public const int WeaponBox = 10002510;
    public const int ReinforcementCoupon = 10002508;
    public const int PermanentCoupon = 10002509;
    private const int DailyLimit = 5;
    private const int PointLimit = 200;
    private const int ReinforcementCost = 5;
    internal const byte ReinforcementLevel = 11;

    internal static bool IsTemporaryWeapon(int itemId) => itemId is >= 100330502 and <= 100330529;

    // 10002509 pairs all 28 selectable 2013 templates with consecutive permanent templates.
    internal static int PermanentWeaponFor(int itemId) => itemId + 36;

    internal static bool IsPermanentWeapon(int itemId) => itemId is >= 100330538 and <= 100330565;

    internal static int ClearsOnDay(GrowthEquipmentProgress progress, int day) =>
        progress.Day == day ? progress.DailyClears : 0;

    internal GrowthEquipmentRedemption? FindRedemption(GrowthEquipmentAction action, GrowthEquipmentProgress progress) =>
        action switch
        {
            GrowthEquipmentAction.Reinforce when !progress.Reinforced && progress.Points >= ReinforcementCost =>
                new(ReinforcementCoupon, progress with { Points = progress.Points - ReinforcementCost, Reinforced = true }),
            GrowthEquipmentAction.MakePermanent when !progress.Permanent && progress.Points >= PointLimit =>
                new(PermanentCoupon, progress with { Points = progress.Points - PointLimit, Permanent = true }),
            _ => null,
        };

    internal GrowthEquipmentProgress? AfterDungeonClear(EventConfiguration configuration, GrowthEquipmentProgress progress, int day)
    {
        var clears = ClearsOnDay(progress, day);
        if (clears >= DailyLimit || progress.Points >= PointLimit) return null;
        var parameters = configuration.Parameters?.Deserialize<GrowthEquipmentParameters>() ?? new();
        return progress with { Points = CappedPoints(progress, parameters.PointsPerClear), Day = day, DailyClears = clears + 1 };
    }

    internal GrowthEquipmentProgress? AfterLogin(GrowthEquipmentProgress progress) => AddPoints(progress, 1);

    internal GrowthEquipmentProgress? AfterLevelGain(GrowthEquipmentProgress progress, int levels) =>
        AddPoints(progress, levels * 10L);

    private static GrowthEquipmentProgress? AddPoints(GrowthEquipmentProgress progress, long increase)
    {
        var points = CappedPoints(progress, increase);
        return points == progress.Points ? null : progress with { Points = points };
    }

    private static int CappedPoints(GrowthEquipmentProgress progress, long increase) =>
        (int)Math.Min(PointLimit, progress.Points + increase);

    internal async ValueTask<bool> HasRewardContentAsync(CancellationToken ct)
    {
        if (await items.PlacementForAsync(WeaponBox, ct).ConfigureAwait(false) is not { WorldClass: ItemWorldClass.Interchangeable }
            || await reinforcement.GetTicketAsync(ReinforcementCoupon, ct).ConfigureAwait(false) is not
                { Kind: EquipmentUpgradeKind.Reinforcement, TargetLevel: ReinforcementLevel, SuccessRatePercent: 100, ApplyMode: "fixed", ApplyValue: -1 }
            || await stackables.GetAsync(PermanentCoupon, ct).ConfigureAwait(false) is not
                { Action: "[change growth equipment]", IsReadable: true })
            return false;
        var box = await packages.DefinitionAsync(WeaponBox, OpeningPackageKind.Selection, ct).ConfigureAwait(false);
        var choices = box.Categories.SelectMany(category => category.Rewards).ToArray();
        if (box.SelectionCount != 1 || choices.Length == 0 || choices.Any(reward => reward.Count != 1 || !IsTemporaryWeapon(reward.ItemId)))
            return false;
        foreach (var weapon in choices.Select(reward => reward.ItemId).Distinct())
            if (!await HasWeaponPairAsync(weapon, PermanentWeaponFor(weapon), ct).ConfigureAwait(false)) return false;
        return true;
    }

    private async ValueTask<bool> HasWeaponPairAsync(int temporaryWeapon, int permanentWeapon, CancellationToken ct) =>
        await items.PlacementForAsync(temporaryWeapon, ct).ConfigureAwait(false) is { WorldClass: ItemWorldClass.Equipment } starter
        && await items.PlacementForAsync(permanentWeapon, ct).ConfigureAwait(false) is
            { WorldClass: ItemWorldClass.Equipment, Lifetime.IsLimited: false } permanent
        && !starter.Lifetime.IsLimited && starter.ItemKind == permanent.ItemKind && starter.Traits == permanent.Traits
        && await items.WornSlotForAsync(temporaryWeapon, ct).ConfigureAwait(false) == EquipmentGrowthDomainService.WeaponSlot
        && await items.WornSlotForAsync(permanentWeapon, ct).ConfigureAwait(false) == EquipmentGrowthDomainService.WeaponSlot;

    internal async ValueTask<bool> RecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);
}
