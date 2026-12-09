using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal sealed class AdventurerTrainingEvent(AdventurerTrainingRules rules, IItemPlacementRuleService items)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventInfoContribution
{
    internal const int NativeEventId = 284;
    internal const byte ActivityTown = IAdventurerTrainingDomainService.ActivityTown;
    // Local calendar entry. Native event 284 has a separate client flow.
    public static ManagedEventDefinition Definition { get; } = new(IAdventurerTrainingDomainService.EventId, "adventurer-training",
        new(0, "initial", false, "冒险家养成", "冒险家养成", "从赛丽亚房间的「我的幸福小家」进入。",
            "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
        [Definition.DetailedInfo(configuration, "") with { EventId = NativeEventId }];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        foreach (var itemId in AdventurerTrainingRewards.RequiredItems)
            if (await items.PlacementForAsync(itemId, ct).ConfigureAwait(false)
                is not { WorldClass: ItemWorldClass.Interchangeable })
                return new($"冒险家养成道具 {itemId} 缺少堆叠物品定义。");
        if (!rules.IsValid) return new("冒险家养成参数超出允许范围。");
        if (rules.CompletionItemId != 0
            && (await items.PlacementForAsync(rules.CompletionItemId, ct).ConfigureAwait(false) is not { } item
                || item.WorldClass != ItemWorldClass.Interchangeable))
            return new("冒险家养成奖励需要可堆叠的道具模板。");
        return new(null);
    }
}

internal sealed record AdventurerTrainingRules(int TownId, int MinimumLevel, int CompletionGold, int CompletionItemId, int CompletionItemCount, int CoinDropPercent, int MaximumPoints = 200)
{
    internal bool IsValid => TownId is >= 0 and < 255 && MinimumLevel is >= 1 and <= 86
        && CompletionGold is >= 0 and <= 100_000 && CoinDropPercent is >= 0 and <= 100
        && MaximumPoints is >= 5 and <= 9_999
        && CompletionItemId >= 0 && CompletionItemCount is >= 1 and <= 99;
}

internal sealed class AdventurerTrainingTownNpcRuleService(AdventurerTrainingRules rules, IEntryPlacementRuleService rooms)
{
    internal async ValueTask<TownNpcPlacement?> ReadPlacementAsync(byte townId, byte areaId, CancellationToken ct) =>
        (rules.TownId == 0 || townId == rules.TownId) && await rooms.IsSeriaRoomAsync(townId, areaId, ct).ConfigureAwait(false)
            ? new TownNpcPlacement(townId, areaId, new(600, 300) { NpcId = 3093 }, FacesLeft: true)
            : null;
}

internal sealed class AdventurerTrainingDungeonRuleService(IDungeonDefinitionSource dungeons)
{
    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);
}

internal static class AdventurerTrainingRegistration
{
    internal static IServiceCollection AddAdventurerTraining(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("AdventurerTraining");
        services.TryAddSingleton(new AdventurerTrainingRules(section.GetValue("TownId", 0),
            section.GetValue("MinimumLevel", 17), section.GetValue("CompletionGold", 0),
            section.GetValue("CompletionItemId", 0), section.GetValue("CompletionItemCount", 1),
            section.GetValue("CoinDropPercent", 15), section.GetValue("MaximumPoints", 200)));
        services.AddManagedEvent<AdventurerTrainingEvent>();
        services.TryAddSingleton<AdventurerTrainingTownNpcRuleService>();
        services.TryAddSingleton<AdventurerTrainingDungeonRuleService>();
        services.TryAddSingleton<IAdventurerTrainingDomainService, AdventurerTrainingDomainService>();
        services.AddSingleton<IWorldDropContribution, AdventurerTrainingWorldDrop>();
        services.AddScoped<AdventurerTrainingOnlineTask>();
        services.AddScheduledTask(new(AdventurerTrainingOnlineTask.TaskId,
            new IntervalTaskSchedule(TimeSpan.FromSeconds(30)), typeof(AdventurerTrainingOnlineTask)));
        return services;
    }
}
